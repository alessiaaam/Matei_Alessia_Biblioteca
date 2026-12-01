
using Biblioteca.Models;
using Microsoft.EntityFrameworkCore;

namespace Biblioteca.Data
{
    public class LibraryContext : DbContext
    {
        public LibraryContext(DbContextOptions<LibraryContext> options)
            : base(options)
        {
        }

        public DbSet<Book> Book { get; set; } = default!;

        public DbSet<Genre> Genre { get; set; } = default!;


        protected override void OnModelCreating(ModelBuilder modelBuilder)
{
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Genre>().HasData
        (
        new Genre { ID = 1, Name = "Roman" },
        new Genre { ID = 2, Name = "Poezie" },
        new Genre { ID = 3, Name = "Istorie" },
        new Genre { ID = 4, Name = "Science Fiction" }
        );
}

    }
}
