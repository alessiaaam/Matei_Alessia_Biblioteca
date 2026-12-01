using Microsoft.EntityFrameworkCore;

namespace Biblioteca.Models
{
    public class Book
    {
        public int ID { get; set; }
        public string Title { get; set; } = "";
        public string Author { get; set; } = "";

        [Precision(10, 2)]
        public decimal Price { get; set; }

        public int? GenreID { get; set; }
        public Genre? Genre { get; set; }
    }
}
