
using Biblioteca.Data;
using Biblioteca.Api;
using Biblioteca.Models;
using Biblioteca.Services;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.ML;
using Microsoft.Extensions.VectorData;
using OllamaSharp;
using CommunityToolkit.VectorData.InMemory;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();

builder.Services.AddDbContext<LibraryContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("LibraryContext")
        ?? throw new InvalidOperationException(
            "Connection string 'LibraryContext' not found.")));

// Model ML.NET pentru recomandari
builder.Services
    .AddPredictionEnginePool<BookRating, BookRatingPrediction>()
    .FromFile(
        modelName: "BookRecommender",
        filePath: "MLModels/BookRecommender.zip",
        watchForChanges: true);

// Model ML.NET pentru clasificarea genului
builder.Services
    .AddPredictionEnginePool<BookText, GenrePrediction>()
    .FromFile(
        modelName: "GenreClassifier",
        filePath: "MLModels/GenreClassifier.zip",
        watchForChanges: true);

// Serviciu pentru reantrenarea modelului de recomandari
builder.Services.AddScoped<RecommenderTrainer>();

// Serviciul pentru recomandari folosit de REST, gRPC si MCP
builder.Services.AddScoped<RecommendationService>();

// Configurare gRPC
builder.Services.AddGrpc();

builder.Services.AddValidation();

// Configurare Ollama
IChatClient chat = new OllamaApiClient(
    new Uri("http://localhost:11434"),
    "llama3.2");

builder.Services.AddChatClient(chat);
builder.Services.AddKeyedSingleton<IChatClient>(
    "ollama",
    new OllamaApiClient(new Uri("http://localhost:11434"), "llama3.2"));

// Configurare embeddings pentru RAG
builder.Services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(
    new OllamaApiClient(
        new Uri("http://localhost:11434"),
        "embeddinggemma"));

builder.Services.AddSingleton<DocumentIndex>();

// OpenAPI
builder.Services.AddOpenApi();

// Configurare server MCP
builder.Services
    .AddMcpServer()
    .WithHttpTransport()
    .WithToolsFromAssembly();

var app = builder.Build();

// Endpoint MCP
app.MapMcp("/mcp");

// Endpoint-uri gRPC
app.MapGrpcService<RecommenderGrpcService>();

app.MapLibraryApi();

// Endpoint pentru recomandarea unei carti
app.MapPost("/api/v2/books/{id:int}/pitch", async (
    int id,
    LibraryContext db,
    IChatClient ai) =>
{
    var b = await db.Book
        .Include(x => x.Author)
        .Include(x => x.Genre)
        .FirstOrDefaultAsync(x => x.ID == id);

    if (b is null)
        return Results.NotFound();

    List<ChatMessage> messages =
    [
        new(ChatRole.System,
            "Ești bibliotecar. Răspunde în română, în cel mult 2 propoziții."),

        new(ChatRole.User,
            $"Recomandă „{b.Title}” de {b.Author?.FullName} " +
            $"({b.Genre?.Name}).")
    ];

    ChatResponse r = await ai.GetResponseAsync(messages);

    return Results.Ok(new { b.Title, Pitch = r.Text });
});

// Endpoint pentru intrebari adresate modelului
app.MapGet("/api/v2/ask", async (
    string q,
    IChatClient ai) =>
{
    return (await ai.GetResponseAsync(q)).Text;
});

// Endpoint pentru recomandari personalizate
app.MapGet("/api/v2/readers/{id:int}/recommendations",
    async (
        int id,
        int? top,
        LibraryContext db,
        PredictionEnginePool<BookRating, BookRatingPrediction> pool) =>
{
    var n = Math.Clamp(top ?? 5, 1, 20);

    // Cartile deja evaluate de cititor
    var rated = await db.Rating
        .Where(r => r.ReaderId == id)
        .Select(r => r.BookID)
        .ToListAsync();

    // Cartile care nu au fost evaluate
    var candidates = await db.Book
        .AsNoTracking()
        .Where(b => !rated.Contains(b.ID))
        .Select(b => new { b.ID, b.Title })
        .ToListAsync();

    // Recomandari calculate de modelul ML.NET
    var recs = candidates
        .Select(b => new RecommendationDto(
            b.ID,
            b.Title,
            pool.Predict(
                "BookRecommender",
                new BookRating
                {
                    UserId = id,
                    BookId = b.ID
                }).Score,
            false))
        .Where(r => !float.IsNaN(r.Score) &&
                    !float.IsInfinity(r.Score))
        .OrderByDescending(r => r.Score)
        .Take(n)
        .ToList();

    // Cold start: media notelor, cu minimum 3 evaluari
    if (recs.Count == 0)
    {
        var fallbackRatings = await db.Rating
            .AsNoTracking()
            .Where(r => !rated.Contains(r.BookID))
            .Select(r => new
            {
                r.BookID,
                Title = r.Book.Title,
                r.Stars
            })
            .ToListAsync();

        recs = fallbackRatings
            .GroupBy(r => new { r.BookID, r.Title })
            .Where(g => g.Count() >= 3)
            .Select(g => new RecommendationDto(
                g.Key.BookID,
                g.Key.Title,
                (float)g.Average(r => r.Stars),
                true))
            .OrderByDescending(r => r.Score)
            .Take(n)
            .ToList();
    }

    return TypedResults.Ok(recs);
})
.WithTags("Recomandări");

// Aplicare migrari si initializare baza de date
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<LibraryContext>();
    db.Database.Migrate();
    LibrarySeed.Seed(db);

    // Construirea indexului RAG
    var index = app.Services.GetRequiredService<DocumentIndex>();
    await index.BuildAsync(
        db,
        Path.Combine(
            app.Environment.ContentRootPath,
            "Docs",
            "regulament.md"));
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "start",
    pattern: "start",
    defaults: new { controller = "Home", action = "Index" });

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
