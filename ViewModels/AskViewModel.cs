using System.ComponentModel.DataAnnotations;

namespace Biblioteca.ViewModels;

public class AskViewModel
{
    [Display(Name = "Întrebarea")]
    [Required(ErrorMessage = "Introdu o întrebare.")]
    [StringLength(1000, ErrorMessage = "Întrebarea poate avea maximum 1000 de caractere.")]
    public string Question { get; set; } = "";

    public string? Answer { get; set; }
    public List<DocumentHit> Sources { get; set; } = [];
    public long Milliseconds { get; set; }
}
