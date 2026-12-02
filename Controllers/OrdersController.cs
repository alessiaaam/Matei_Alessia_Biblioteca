
using System;
using System.Linq;
using System.Threading.Tasks;
using Biblioteca.Data;
using Biblioteca.Models;
using Biblioteca.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace Biblioteca.Controllers
{
    public class OrdersController : Controller
    {
        private readonly LibraryContext _context;

        public OrdersController(LibraryContext context)
        {
            _context = context;
        }

        // LISTA COMENZILOR: nume cititor, titlu carte, sortare și filtrare
        public async Task<IActionResult> Index(int? customerID)
        {
            ViewData["CustomerID"] = new SelectList(
                _context.Customer.OrderBy(c => c.Name),
                "CustomerID",
                "Name",
                customerID
            );

            var orders = _context.Order
                .Include(o => o.Customer)
                .Include(o => o.Book)
                .AsQueryable();

            if (customerID.HasValue)
            {
                orders = orders.Where(o => o.CustomerID == customerID.Value);
            }

            orders = orders.OrderByDescending(o => o.OrderDate);

            return View(await orders.AsNoTracking().ToListAsync());
        }

        // DETALII COMANDĂ
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var order = await _context.Order
                .Include(o => o.Customer)
                .Include(o => o.Book)
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.OrderID == id);

            if (order == null)
            {
                return NotFound();
            }

            return View(order);
        }

        // FORMULAR COMANDĂ NOUĂ
        public IActionResult Create()
        {
            LoadDropdowns();

            var viewModel = new OrderEditViewModel
            {
                OrderDate = DateTime.Today
            };

            return View(viewModel);
        }

        // SALVARE COMANDĂ NOUĂ
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(OrderEditViewModel vm)
        {
            if (!ModelState.IsValid)
            {
                LoadDropdowns(vm.CustomerID, vm.BookID);
                return View(vm);
            }

            var order = new Order
            {
                CustomerID = vm.CustomerID,
                BookID = vm.BookID,
                OrderDate = vm.OrderDate
            };

            _context.Order.Add(order);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        // FORMULAR EDITARE
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var order = await _context.Order.FindAsync(id);

            if (order == null)
            {
                return NotFound();
            }

            var viewModel = new OrderEditViewModel
            {
                OrderID = order.OrderID,
                CustomerID = order.CustomerID,
                BookID = order.BookID,
                OrderDate = order.OrderDate
            };

            LoadDropdowns(viewModel.CustomerID, viewModel.BookID);

            return View(viewModel);
        }

        // SALVARE MODIFICĂRI
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            OrderEditViewModel vm)
        {
            if (id != vm.OrderID)
            {
                return NotFound();
            }

            if (!ModelState.IsValid)
            {
                LoadDropdowns(vm.CustomerID, vm.BookID);
                return View(vm);
            }

            var order = await _context.Order.FindAsync(id);

            if (order == null)
            {
                return NotFound();
            }

            order.CustomerID = vm.CustomerID;
            order.BookID = vm.BookID;
            order.OrderDate = vm.OrderDate;

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        // ȘTERGERE COMANDĂ
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var order = await _context.Order
                .Include(o => o.Customer)
                .Include(o => o.Book)
                .FirstOrDefaultAsync(o => o.OrderID == id);

            if (order == null)
            {
                return NotFound();
            }

            return View(order);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var order = await _context.Order.FindAsync(id);

            if (order != null)
            {
                _context.Order.Remove(order);
            }

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        // POPULARE DROPDOWN-URI
        private void LoadDropdowns(
            int? selectedCustomer = null,
            int? selectedBook = null)
        {
            ViewData["CustomerID"] = new SelectList(
                _context.Customer.OrderBy(c => c.Name),
                "CustomerID",
                "Name",
                selectedCustomer
            );

            ViewData["BookID"] = new SelectList(
                _context.Book.OrderBy(b => b.Title),
                "ID",
                "Title",
                selectedBook
            );
        }
    }
}
