using System.ComponentModel.DataAnnotations;

namespace VeterinerKlinik.Models;

// Veterinerin haftanin belirli bir gununde randevu kabul ettigi saat araligi
public class MusaitlikSaati
{
    public int Id { get; set; }

    public int VeterinerId { get; set; }
    public Veteriner? Veteriner { get; set; }

    [Display(Name = "Gün")]
    public DayOfWeek Gun { get; set; }

    [DataType(DataType.Time)]
    [Display(Name = "Başlangıç")]
    public TimeOnly BaslangicSaati { get; set; }

    [DataType(DataType.Time)]
    [Display(Name = "Bitiş")]
    public TimeOnly BitisSaati { get; set; }
}
