using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace VeterinerKlinik.ViewModels;

public class RandevuFormModel
{
    [Required(ErrorMessage = "Evcil hayvan seçin.")]
    [Display(Name = "Evcil Hayvan")]
    public int? EvcilHayvanId { get; set; }

    [Required(ErrorMessage = "Hizmet seçin.")]
    [Display(Name = "Hizmet")]
    public int? HizmetId { get; set; }

    [Required(ErrorMessage = "Veteriner seçin.")]
    [Display(Name = "Veteriner")]
    public int? VeterinerId { get; set; }

    [Required(ErrorMessage = "Tarih seçin.")]
    [DataType(DataType.Date)]
    public DateOnly? Tarih { get; set; }

    [Required(ErrorMessage = "Saat seçin.")]
    [DataType(DataType.Time)]
    public TimeOnly? Saat { get; set; }

    public List<SelectListItem> Hayvanlar { get; set; } = new();
    public List<SelectListItem> Hizmetler { get; set; } = new();
    public List<SelectListItem> Veterinerler { get; set; } = new();
}
