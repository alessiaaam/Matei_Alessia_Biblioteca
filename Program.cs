
using Biblioteca.Data;
using Biblioteca.Api;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.ML;
using OllamaSharp;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();

builder.Services.AddDbContext<LibraryContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("LibraryContext")
        ?? throw new InvalidOperationException(
            "Connection string 'LibraryContext' not found.")));

// Configurare model ML.NET pentru recomandari
builder.Services
    .AddPredictionEnginePool<BookRating, BookRatingPrediction>()
    .FromFile(
        modelName: "BookRecommender",
        filePath: "MLModels/BookRecommender.zip",
        watchForChanges: true);

builder.Services.AddValidation();

// Configurare Ollama
IChatClient chat = new OllamaApiClient(
    new Uri("http://localhost:11434"),
    "llama3.2");

builder.Services.AddChatClient(chat);

// OpenAPI
builder.Services.AddOpenApi();

var app = builder.Build();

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

// Endpoint pentru întrebări adresate modelului
app.MapGet("/api/v2/ask", async (
    string q,
    IChatClient ai) =>
{
    return (await ai.GetResponseAsync(q)).Text;
});

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<LibraryContext>();
    db.Database.Migrate();
    LibrarySeed.Seed(db);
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
