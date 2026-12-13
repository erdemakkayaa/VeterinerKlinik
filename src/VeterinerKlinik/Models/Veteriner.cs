using System.ComponentModel.DataAnnotations;

namespace VeterinerKlinik.Models;

// Klinikte calisan veteriner hekim
public class Veteriner
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Ad zorunludur.")]
    [StringLength(50)]
    public string Ad { get; set; } = string.Empty;

    [Required(ErrorMessage = "Soyad zorunludur.")]
    [StringLength(50)]
    public string Soyad { get; set; } = string.Empty;

    // Kucuk hayvan, egzotik hayvan, cerrahi, dermatoloji vb.
    [Required(ErrorMessage = "Uzmanlık alanı zorunludur.")]
    [StringLength(100)]
    [Display(Name = "Uzmanlık Alanı")]
    public string UzmanlikAlani { get; set; } = string.Empty;

    [Phone]
    [StringLength(20)]
    public string? Telefon { get; set; }

    // Veterinerin giris yaptigi kullanici hesabi
    public string? KullaniciId { get; set; }
    public Kullanici? Kullanici { get; set; }

    [Display(Name = "Ad Soyad")]
    public string AdSoyad => $"{Ad} {Soyad}";

    public ICollection<Hizmet> Hizmetler { get; set; } = new List<Hizmet>();
    public ICollection<MusaitlikSaati> MusaitlikSaatleri { get; set; } = new List<MusaitlikSaati>();
    public ICollection<Randevu> Randevular { get; set; } = new List<Randevu>();
}
