
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Biblioteca.Data;
using Biblioteca.Models;
using Biblioteca.ViewModels;

namespace Biblioteca.Controllers
{
    public class BooksController : Controller
    {
        private readonly LibraryContext _context;

        public BooksController(LibraryContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var libraryContext = _context.Book.Include(b => b.Genre);
            return View(await libraryContext.ToListAsync());
        }

        public async Task<IActionResult> Details(int? id)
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

            return RedirectToAction(nameof(Index));
        }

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

            return RedirectToAction(nameof(Index));
        }

        private bool BookExists(int id)
        {
            return _context.Book.Any(e => e.ID == id);
        }
    }
}
