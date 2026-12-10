// Rag/DocumentIndex.cs
// Colecția vectorială a Bibliotecii (în memorie): regulamentul + descrierile cărților.
// Se construiește o dată, la pornirea aplicației (vezi Program_fragmente.txt).
using Biblioteca.Data;
using CommunityToolkit.VectorData.InMemory;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.VectorData;

public class DocumentIndex
{
    // ---------- Misiunea 3 · Partea B: schimbați modul și reporniți Biblioteca ----------
    public const string ChunkMode = "sectiuni";          // "document" | "sectiuni" | "propozitii"
    private readonly VectorStoreCollection<string, DocumentChunk> _collection;
    private readonly ILogger<DocumentIndex> _log;
    private readonly HashSet<int> _indexedBookIds = [];
    private readonly object _countLock = new();

    public DocumentIndex(IEmbeddingGenerator<string, Embedding<float>> embeddings, ILogger<DocumentIndex> log)
    {
        _log = log;
        var store = new InMemoryVectorStore(new() { EmbeddingGenerator = embeddings });
        _collection = store.GetCollection<string, DocumentChunk>("biblioteca");
    }

    public int Count { get; private set; }

    public async Task BuildAsync(LibraryContext db, string regulamentPath, CancellationToken ct = default)
    {
        await _collection.EnsureCollectionExistsAsync(ct);

        // 1 · regulamentul, împărțit în fragmente
        var parts = Chunker.Split(await File.ReadAllTextAsync(regulamentPath, ct), ChunkMode);
        for (int i = 0; i < parts.Count; i++)
        {
            await _collection.UpsertAsync(new DocumentChunk
            {
                Id = $"regulament-{i + 1:00}",
                Source = "regulament",
                Title = parts[i].Title,
                Text = parts[i].Text,
                Embedding = parts[i].Text                  // din acest text se calculează vectorul
            }, ct);
        }

        // 2 · descrierile cărților din baza de date (câte un fragment pe carte)
        var books = await db.Book.AsNoTracking()
            .Where(b => b.Description != null)
            .Select(b => new
            {
                b.ID, b.Title, b.Description,
                Author = b.Author == null ? "" : b.Author.FirstName + " " + b.Author.LastName,
                Genre = b.Genre == null ? "" : b.Genre.Name
            })
            .ToListAsync(ct);

        foreach (var b in books)
        {
            await UpsertBookAsync(
                b.ID, b.Title, b.Author, b.Genre, b.Description!, ct);
        }

        lock (_countLock)
        {
            _indexedBookIds.Clear();
            _indexedBookIds.UnionWith(books.Select(b => b.ID));
            Count = parts.Count + _indexedBookIds.Count;
        }

        _log.LogInformation("RAG: {Parts} fragmente din regulament ({Mode}) + {Books} cărți indexate.",
            parts.Count, ChunkMode, books.Count);
    }

    public async Task IndexBookAsync(LibraryContext db, int bookId, CancellationToken ct = default)
    {
        var book = await db.Book.AsNoTracking()
            .Where(b => b.ID == bookId)
            .Select(b => new
            {
                b.ID,
                b.Title,
                b.Description,
                Author = b.Author == null ? "" : b.Author.FirstName + " " + b.Author.LastName,
                Genre = b.Genre == null ? "" : b.Genre.Name
            })
            .SingleOrDefaultAsync(ct);

        if (book is null || string.IsNullOrWhiteSpace(book.Description))
        {
            await RemoveBookAsync(bookId, ct);
            return;
        }

        await UpsertBookAsync(book.ID, book.Title, book.Author, book.Genre, book.Description, ct);

        lock (_countLock)
        {
            if (_indexedBookIds.Add(bookId))
            {
                Count++;
            }
        }
    }

    public async Task RemoveBookAsync(int bookId, CancellationToken ct = default)
    {
        await _collection.DeleteAsync($"carte-{bookId}", ct);

        lock (_countLock)
        {
            if (_indexedBookIds.Remove(bookId))
            {
                Count--;
            }
        }
    }

    public async Task<List<DocumentHit>> SearchAsync(string query, int top, string? source, CancellationToken ct = default)
    {
        var options = source is null
            ? null
            : new VectorSearchOptions<DocumentChunk> { Filter = c => c.Source == source };

        var hits = new List<DocumentHit>();
        await foreach (var r in _collection.SearchAsync(query, top, options, ct))
            hits.Add(new DocumentHit(r.Record.Source, r.Record.Title, r.Record.Text,
                                     Math.Round(r.Score ?? 0, 3)));
        return hits;
    }

    private Task UpsertBookAsync(
        int id, string title, string author, string genre, string description, CancellationToken ct)
    {
        var text = $"{title}, de {author} ({genre}). {description}";
        return _collection.UpsertAsync(new DocumentChunk
        {
            Id = $"carte-{id}",
            Source = "carte",
            Title = $"{title} (ID {id})",
            Text = text,
            Embedding = text
        }, ct);
    }
}
