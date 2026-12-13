using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace VeterinerKlinik.Models;

// Identity kullanicisi. Admin, Veteriner ve Uye (hayvan sahibi) bu sinifla giris yapar.
public class Kullanici : IdentityUser
{
    [StringLength(50)]
    public string Ad { get; set; } = string.Empty;

    [StringLength(50)]
    public string Soyad { get; set; } = string.Empty;

    public ICollection<EvcilHayvan> EvcilHayvanlar { get; set; } = new List<EvcilHayvan>();
}
