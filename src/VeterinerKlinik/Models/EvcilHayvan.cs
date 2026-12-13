using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace VeterinerKlinik.Models;

public class EvcilHayvan
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Hayvanın adı zorunludur.")]
    [StringLength(50)]
    public string Ad { get; set; } = string.Empty;

    // Kedi, kopek, kus vb.
    [Required(ErrorMessage = "Tür zorunludur.")]
    [StringLength(50)]
    [Display(Name = "Tür")]
    public string Tur { get; set; } = string.Empty;

    [StringLength(50)]
    [Display(Name = "Irk")]
    public string? Irk { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Doğum Tarihi")]
    public DateOnly DogumTarihi { get; set; }

    [Range(0.01, 1000, ErrorMessage = "Kilo 0,01 ile 1000 arasında olmalıdır.")]
    [Column(TypeName = "decimal(6,2)")]
    [Display(Name = "Kilo (kg)")]
    public decimal Kilo { get; set; }

    [Display(Name = "Fotoğraf")]
    public string? FotografYolu { get; set; }

    // Hayvan sahibinin (Uye) kullanici id'si
    [Required]
    public string SahipId { get; set; } = string.Empty;
    public Kullanici? Sahip { get; set; }

    public ICollection<AsiKaydi> AsiKayitlari { get; set; } = new List<AsiKaydi>();
    public ICollection<Randevu> Randevular { get; set; } = new List<Randevu>();
}
