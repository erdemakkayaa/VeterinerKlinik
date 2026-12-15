using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Data;
using VeterinerKlinik.Models;

namespace VeterinerKlinik.Services;

// Kim hangi hayvani gorebilir? MVC, API ve MCP ayni kurali buradan kullanir.
// Uye yalnizca kendi hayvanlarini, Admin ve Veteriner tum hayvanlari gorur.
public class ErisimServisi
{
    private readonly UygulamaDbContext _db;

    public ErisimServisi(UygulamaDbContext db)
    {
        _db = db;
    }

    public static string? KullaniciId(ClaimsPrincipal kullanici) =>
        kullanici.FindFirstValue(ClaimTypes.NameIdentifier);

    public static bool PersonelMi(ClaimsPrincipal kullanici) =>
        kullanici.IsInRole(Roller.Admin) || kullanici.IsInRole(Roller.Veteriner);

    // Kullanicinin gorebilecegi hayvanlar (sorgu olarak; filtre veritabaninda calisir)
    public IQueryable<EvcilHayvan> GorulebilirHayvanlar(ClaimsPrincipal kullanici)
    {
        if (PersonelMi(kullanici))
            return _db.EvcilHayvanlar;

        var id = KullaniciId(kullanici);
        return _db.EvcilHayvanlar.Where(h => h.SahipId == id);
    }

    public Task<bool> HayvanaErisebilirMi(ClaimsPrincipal kullanici, int hayvanId) =>
        GorulebilirHayvanlar(kullanici).AnyAsync(h => h.Id == hayvanId);
}
