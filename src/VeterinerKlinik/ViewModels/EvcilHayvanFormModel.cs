using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace VeterinerKlinik.ViewModels;

public class EvcilHayvanFormModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Hayvanın adı zorunludur.")]
    [StringLength(50)]
    public string Ad { get; set; } = string.Empty;

    [Required(ErrorMessage = "Tür zorunludur.")]
    [StringLength(50)]
    [Display(Name = "Tür")]
    public string Tur { get; set; } = string.Empty;

    [StringLength(50)]
    public string? Irk { get; set; }

    [Required(ErrorMessage = "Doğum tarihi zorunludur.")]
    [DataType(DataType.Date)]
    [Display(Name = "Doğum Tarihi")]
    public DateOnly DogumTarihi { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    [Range(0.01, 1000, ErrorMessage = "Kilo 0.01 ile 1000 arasında olmalıdır.")]
    [Display(Name = "Kilo (kg)")]
    public decimal Kilo { get; set; }

    [Display(Name = "Fotoğraf (jpg/png, en fazla 2 MB)")]
    public IFormFile? Fotograf { get; set; }

    public string? MevcutFotografYolu { get; set; }

    // Yalnizca Admin icin: hayvanin sahibi
    [Display(Name = "Sahibi")]
    public string? SahipId { get; set; }

    public List<SelectListItem> Sahipler { get; set; } = new();
}
