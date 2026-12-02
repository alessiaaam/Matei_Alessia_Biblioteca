
using System;
using System.ComponentModel.DataAnnotations;

namespace Biblioteca.ViewModels
{
    public class OrderEditViewModel
    {
        public int OrderID { get; set; }

        [Required]
        public int CustomerID { get; set; }

        [Required]
        public int BookID { get; set; }

        [Required]
        [DataType(DataType.Date)]
        public DateTime OrderDate { get; set; } = DateTime.Today;
    }
}
