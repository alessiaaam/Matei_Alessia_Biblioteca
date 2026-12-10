
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.ML;
using Biblioteca.Data;
using Biblioteca.Models;
using Biblioteca.ViewModels;

namespace Biblioteca.Controllers
{
    public class BooksController : Controller
    {
        private readonly LibraryContext _context;
        private readonly DocumentIndex _documentIndex;

        public BooksController(LibraryContext context, DocumentIndex documentIndex)
        {
            _context = context;
            _documentIndex = documentIndex;
        }

        // LISTA CĂRȚILOR: proiecție, sortare, căutare, filtrare și paginare
        public async Task<IActionResult> Index(
            string? sortOrder,
            string? currentFilter,
            string? searchString,
            int? pageNumber,
            int? genreID)
        {
            ViewData["CurrentSort"] = sortOrder;

            ViewData["TitleSortParm"] =
                sortOrder == "title" ? "title_desc" : "title";

            ViewData["PriceSortParm"] =
                sortOrder == "price" ? "price_desc" : "price";

            ViewData["AuthorSortParm"] =
                sortOrder == "author" ? "author_desc" : "author";

            ViewData["CurrentGenre"] = genreID;

            ViewData["GenreID"] = new SelectList(
                _context.Genre.OrderBy(g => g.Name),
                "ID",
                "Name",
                genreID
            );

            // La o căutare nouă revenim la prima pagină
            if (searchString != null)
            {
                pageNumber = 1;
            }
            else
            {
                searchString = currentFilter;
            }

            ViewData["CurrentFilter"] = searchString;

            var books = _context.Book.AsQueryable();

            // Căutare după titlu
            if (!string.IsNullOrEmpty(searchString))
            {
                books = books.Where(b => b.Title.Contains(searchString));
            }

            // Filtrare după gen
            if (genreID.HasValue)
            {
                books = books.Where(b => b.GenreID == genreID.Value);
            }

            // Sortare
            books = sortOrder switch
            {
                "title" => books.OrderBy(b => b.Title),

                "title_desc" => books.OrderByDescending(b => b.Title),

                "price" => books.OrderBy(b => b.Price),

                "price_desc" => books.OrderByDescending(b => b.Price),

                "author" => books
                    .OrderBy(b => b.Author != null ? b.Author.LastName : "")
                    .ThenBy(b => b.Author != null ? b.Author.FirstName : ""),

                "author_desc" => books
                    .OrderByDescending(b => b.Author != null ? b.Author.LastName : "")
                    .ThenByDescending(b => b.Author != null ? b.Author.FirstName : ""),

                // B1: preț descrescător implicit
                _ => books.OrderByDescending(b => b.Price)
            };

            // Proiecție Select
            var rows = books.Select(b => new BookListItem(
                b.ID,
                b.Title,
                b.Author != null
                    ? b.Author.FirstName + " " + b.Author.LastName
                    : "",
                b.Genre != null ? b.Genre.Name : "",
                b.Price,
                b.Orders.Count
            ));

            // A0: 4 cărți pe pagină
            const int pageSize = 4;

            var result = await PaginatedList<BookListItem>.CreateAsync(
                rows,
                pageNumber ?? 1,
                pageSize
            );

            return View(result);
        }

        // DETALII CARTE
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var book = await _context.Book
                .Include(b => b.Author)
                .Include(b => b.Genre)
                .Include(b => b.Orders)
                    .ThenInclude(o => o.Customer)
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.ID == id);

            if (book == null)
            {
                return NotFound();
            }

            return View(book);
        }

        // CREARE CARTE
        public IActionResult Create()
        {
            ViewData["AuthorID"] = new SelectList(
                _context.Author.OrderBy(a => a.LastName),
                "ID", "FullName");

            ViewData["GenreID"] = new SelectList(
                _context.Genre.OrderBy(g => g.Name),
                "ID", "Name");

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("ID,Title,Year,Price,Description,AuthorID,GenreID")] Book book)
        {
            if (ModelState.IsValid)
            {
                _context.Add(book);
                await _context.SaveChangesAsync();
                await _documentIndex.IndexBookAsync(_context, book.ID);

                return RedirectToAction(nameof(Index));
            }

            ViewData["AuthorID"] = new SelectList(
                _context.Author.OrderBy(a => a.LastName),
                "ID", "FullName", book.AuthorID);

            ViewData["GenreID"] = new SelectList(
                _context.Genre.OrderBy(g => g.Name),
                "ID", "Name", book.GenreID);

            return View(book);
        }

        // EDITARE CARTE
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var book = await _context.Book.FindAsync(id);

            if (book == null)
            {
                return NotFound();
            }

            var viewModel = new BookEditViewModel
            {
                ID = book.ID,
                Title = book.Title,
                Price = book.Price,
                AuthorID = book.AuthorID,
                GenreID = book.GenreID
            };

            ViewData["AuthorID"] = new SelectList(
                _context.Author.OrderBy(a => a.LastName),
                "ID", "FullName", book.AuthorID);

            ViewData["GenreID"] = new SelectList(
                _context.Genre.OrderBy(g => g.Name),
                "ID", "Name", book.GenreID);

            return View(viewModel);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id, BookEditViewModel vm)
        {
            if (id != vm.ID)
            {
                return NotFound();
            }

            if (!ModelState.IsValid)
            {
                ViewData["AuthorID"] = new SelectList(
                    _context.Author.OrderBy(a => a.LastName),
                    "ID", "FullName", vm.AuthorID);

                ViewData["GenreID"] = new SelectList(
                    _context.Genre.OrderBy(g => g.Name),
                    "ID", "Name", vm.GenreID);

                return View(vm);
            }

            var book = await _context.Book.FindAsync(id);

            if (book == null)
            {
                return NotFound();
            }

            book.Title = vm.Title;
            book.Price = vm.Price;
            book.AuthorID = vm.AuthorID;
            book.GenreID = vm.GenreID;

            await _context.SaveChangesAsync();
            await _documentIndex.IndexBookAsync(_context, book.ID);

            return RedirectToAction(nameof(Index));
        }

        // ȘTERGERE CARTE
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var book = await _context.Book
                .Include(b => b.Genre)
                .FirstOrDefaultAsync(m => m.ID == id);

            if (book == null)
            {
                return NotFound();
            }

            return View(book);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var book = await _context.Book.FindAsync(id);

            if (book != null)
            {
                _context.Book.Remove(book);
            }

            await _context.SaveChangesAsync();
            await _documentIndex.RemoveBookAsync(id);

            return RedirectToAction(nameof(Index));
        }

        // Request pentru sugerarea genului
        public record SuggestGenreRequest(string Description);

        // Sugereaza genul unei carti pe baza descrierii
        [HttpPost]
        public IActionResult SuggestGenre(
            [FromBody] SuggestGenreRequest req,
            [FromServices] PredictionEnginePool<BookText, GenrePrediction> pool)
        {
            if (string.IsNullOrWhiteSpace(req.Description))
                return BadRequest("Descrierea este goală.");

            var prediction = pool.Predict(
                "GenreClassifier",
                new BookText
                {
                    Description = req.Description
                });

            return Json(new
            {
                genre = prediction.Genre,
                confidence = prediction.Score.Max()
            });
        }

        private bool BookExists(int id)
        {
            return _context.Book.Any(e => e.ID == id);
        }
    }
}
