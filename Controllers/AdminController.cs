
using Biblioteca.Data;
using Biblioteca.Models;
using Biblioteca.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Biblioteca.Controllers
{
    public class AdminController(
        LibraryContext db,
        RecommenderTrainer trainer) : Controller
    {
        public async Task<IActionResult> Index()
        {
            ViewBag.Ratings = await db.Rating.CountAsync();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ImportRatings(IFormFile? file)
        {
            if (file == null || file.Length == 0)
            {
                TempData["Msg"] = "Alegeți un fișier CSV.";
                return RedirectToAction(nameof(Index));
            }

            if (!Path.GetExtension(file.FileName)
                .Equals(".csv", StringComparison.OrdinalIgnoreCase))
            {
                TempData["Msg"] = "Fișierul trebuie să fie CSV.";
                return RedirectToAction(nameof(Index));
            }

            var ratings = new List<Rating>();

            using var reader = new StreamReader(file.OpenReadStream());

            await reader.ReadLineAsync();

            string? line;

            while ((line = await reader.ReadLineAsync()) != null)
            {
                var p = line.Split(',');

                if (p.Length < 3 ||
                    !int.TryParse(p[0], out var userId) ||
                    !int.TryParse(p[1], out var bookId) ||
                    !int.TryParse(p[2], out var stars))
                {
                    continue;
                }

                if (userId <= 0 || stars < 1 || stars > 5)
                    continue;

                ratings.Add(new Rating
                {
                    ReaderId = userId,
                    BookID = bookId,
                    Stars = stars,
                    CreatedAt = DateTime.UtcNow
                });
            }

            var bookIds = ratings
                .Select(r => r.BookID)
                .Distinct()
                .ToList();

            var existingBookIds = await db.Book
                .Where(b => bookIds.Contains(b.ID))
                .Select(b => b.ID)
                .ToListAsync();

            var validBookIds = existingBookIds.ToHashSet();

            ratings = ratings
                .Where(r => validBookIds.Contains(r.BookID))
                .ToList();

            var existingRatings = await db.Rating
                .Select(r => new { r.ReaderId, r.BookID })
                .ToListAsync();

            var existingKeys = existingRatings
                .Select(r => (r.ReaderId, r.BookID))
                .ToHashSet();

            var newRatings = ratings
                .Where(r => existingKeys.Add((r.ReaderId, r.BookID)))
                .ToList();

            db.Rating.AddRange(newRatings);
            await db.SaveChangesAsync();

            TempData["Msg"] =
                $"Au fost importate {newRatings.Count} evaluări noi. " +
                $"Au fost ignorate {ratings.Count - newRatings.Count} duplicate.";

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Retrain()
        {
            try
            {
                var (rmse, count) = await trainer.TrainAsync();

                TempData["Msg"] =
                    $"Model reantrenat pe {count} evaluări. RMSE = {rmse:0.00}";
            }
            catch (Exception ex)
            {
                TempData["Msg"] =
                    $"Eroare la reantrenarea modelului: {ex.Message}";
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
