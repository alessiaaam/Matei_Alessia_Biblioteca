
using Biblioteca.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.ML;
using Microsoft.ML.Trainers;

namespace Biblioteca.Services
{
    public class RecommenderTrainer(
        LibraryContext db,
        IWebHostEnvironment env)
    {
        public async Task<(double Rmse, int Count)> TrainAsync()
        {
            // 1. Citim evaluările din baza de date
            var ratings = await db.Rating
                .AsNoTracking()
                .Select(r => new BookRating
                {
                    UserId = r.ReaderId,
                    BookId = r.BookID,
                    Rating = r.Stars
                })
                .ToListAsync();

            if (ratings.Count < 2)
            {
                throw new InvalidOperationException(
                    "Sunt necesare cel puțin două evaluări pentru antrenare.");
            }

            // 2. Inițializăm ML.NET
            var ml = new MLContext(seed: 1);

            IDataView data = ml.Data.LoadFromEnumerable(ratings);

            var split = ml.Data.TrainTestSplit(
                data,
                testFraction: 0.2);

            // 3. Configurăm Matrix Factorization
            var options = new MatrixFactorizationTrainer.Options
            {
                MatrixColumnIndexColumnName = "UserKey",
                MatrixRowIndexColumnName = "BookKey",
                LabelColumnName = "Label",
                NumberOfIterations = 50,
                ApproximationRank = 64
            };

            // 4. Construim pipeline-ul
            var pipeline = ml.Transforms.Conversion.MapValueToKey(
                    "UserKey", "UserId")
                .Append(ml.Transforms.Conversion.MapValueToKey(
                    "BookKey", "BookId"))
                .Append(ml.Recommendation()
                    .Trainers.MatrixFactorization(options));

            // 5. Antrenăm modelul
            ITransformer model = pipeline.Fit(split.TrainSet);

            // 6. Evaluăm modelul
            var metrics = ml.Regression.Evaluate(
                model.Transform(split.TestSet));

            // 7. Salvăm modelul în proiectul MVC
            var modelDirectory = Path.Combine(
                env.ContentRootPath,
                "MLModels");

            Directory.CreateDirectory(modelDirectory);

            var modelPath = Path.Combine(
                modelDirectory,
                "BookRecommender.zip");

            ml.Model.Save(model, data.Schema, modelPath);

            return (metrics.RootMeanSquaredError, ratings.Count);
        }
    }
}
