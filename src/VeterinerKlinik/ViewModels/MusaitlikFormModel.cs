using System.ComponentModel.DataAnnotations;
using VeterinerKlinik.Models;

namespace VeterinerKlinik.ViewModels;

public class MusaitlikFormModel
{
    public int VeterinerId { get; set; }
    public string VeterinerAdi { get; set; } = string.Empty;

    [Display(Name = "Gün")]
    public DayOfWeek Gun { get; set; } = DayOfWeek.Monday;

    [Required]
    [DataType(DataType.Time)]
    [Display(Name = "Başlangıç")]
    public TimeOnly BaslangicSaati { get; set; } = new(9, 0);

    [Required]
    [DataType(DataType.Time)]
    [Display(Name = "Bitiş")]
    public TimeOnly BitisSaati { get; set; } = new(17, 0);

    public List<MusaitlikSaati> MevcutSaatler { get; set; } = new();
}
