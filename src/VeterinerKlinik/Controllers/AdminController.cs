using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Data;
using VeterinerKlinik.Models;
using VeterinerKlinik.Services;

namespace VeterinerKlinik.Controllers;

// Admin paneli: ozet sayilar, bekleyen randevular, ciro raporu ve kullanicilar
[Authorize(Roles = Roller.Admin)]
public class AdminController : Controller
{
    private readonly UygulamaDbContext _db;
    private readonly RaporServisi _rapor;
    private readonly UserManager<Kullanici> _kullaniciYoneticisi;

    public AdminController(UygulamaDbContext db, RaporServisi rapor, UserManager<Kullanici> kullaniciYoneticisi)
    {
        _db = db;
        _rapor = rapor;
        _kullaniciYoneticisi = kullaniciYoneticisi;
    }

    public async Task<IActionResult> Index(DateOnly? baslangic, DateOnly? bitis)
    {
        var bugun = DateTime.Today;
        var yarin = bugun.AddDays(1);

        ViewBag.UyeSayisi = (await _kullaniciYoneticisi.GetUsersInRoleAsync(Roller.Uye)).Count;
        ViewBag.HayvanSayisi = await _db.EvcilHayvanlar.CountAsync();
        ViewBag.VeterinerSayisi = await _db.Veterinerler.CountAsync();
        ViewBag.HizmetSayisi = await _db.Hizmetler.CountAsync();
        ViewBag.BugunkuRandevular = await _db.Randevular.AsNoTracking()
            .Include(r => r.EvcilHayvan).Include(r => r.Hizmet).Include(r => r.Veteriner)
            .Where(r => r.BaslangicZamani >= bugun && r.BaslangicZamani < yarin && r.Durum == RandevuDurumu.Onaylandi)
            .OrderBy(r => r.BaslangicZamani)
            .ToListAsync();
        ViewBag.BekleyenRandevular = await _db.Randevular.AsNoTracking()
            .Include(r => r.EvcilHayvan).Include(r => r.Hizmet).Include(r => r.Veteriner)
            .Where(r => r.Durum == RandevuDurumu.Bekliyor)
            .OrderBy(r => r.BaslangicZamani)
            .Take(10)
            .ToListAsync();

        var otuzGun = DateOnly.FromDateTime(bugun.AddDays(30));
        var yaklasanAsiSayisi = await _db.AsiKayitlari.CountAsync(a => a.SonrakiDozTarihi != null && a.SonrakiDozTarihi <= otuzGun);
        ViewBag.YaklasanAsiSayisi = yaklasanAsiSayisi;

        ViewData["Baslangic"] = baslangic?.ToString("yyyy-MM-dd");
        ViewData["Bitis"] = bitis?.ToString("yyyy-MM-dd");
        return View(await _rapor.HizmetCiroRaporuAsync(baslangic, bitis));
    }

    public async Task<IActionResult> Kullanicilar()
    {
        var kullanicilar = await _kullaniciYoneticisi.Users.AsNoTracking().OrderBy(k => k.Ad).ToListAsync();
        var liste = new List<(Kullanici Kullanici, IList<string> Roller)>();
        foreach (var k in kullanicilar)
            liste.Add((k, await _kullaniciYoneticisi.GetRolesAsync(k)));
        return View(liste);
    }
}
