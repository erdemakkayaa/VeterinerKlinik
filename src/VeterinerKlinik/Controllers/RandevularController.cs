using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Data;
using VeterinerKlinik.Models;
using VeterinerKlinik.Services;
using VeterinerKlinik.ViewModels;

namespace VeterinerKlinik.Controllers;

[Authorize]
public class RandevularController : Controller
{
    private readonly UygulamaDbContext _db;
    private readonly RandevuServisi _randevuServisi;
    private readonly ErisimServisi _erisim;

    public RandevularController(UygulamaDbContext db, RandevuServisi randevuServisi, ErisimServisi erisim)
    {
        _db = db;
        _randevuServisi = randevuServisi;
        _erisim = erisim;
    }

    public async Task<IActionResult> Index(RandevuDurumu? durum)
    {
        var sorgu = _randevuServisi.GorulebilirRandevular(User)
            .AsNoTracking()
            .Include(r => r.EvcilHayvan)
            .Include(r => r.Hizmet)
            .Include(r => r.Veteriner)
            .AsQueryable();
        if (durum is not null)
            sorgu = sorgu.Where(r => r.Durum == durum);

        ViewData["Durum"] = durum;
        return View(await sorgu.OrderByDescending(r => r.BaslangicZamani).ToListAsync());
    }

    public async Task<IActionResult> Details(int id)
    {
        var randevu = await _randevuServisi.GorulebilirRandevular(User)
            .AsNoTracking()
            .Include(r => r.EvcilHayvan).ThenInclude(h => h!.Sahip)
            .Include(r => r.Hizmet)
            .Include(r => r.Veteriner)
            .FirstOrDefaultAsync(r => r.Id == id);
        return randevu is null ? NotFound() : View(randevu);
    }

    [Authorize(Roles = Roller.Uye + "," + Roller.Admin)]
    public async Task<IActionResult> Create(int? hayvanId)
    {
        var model = new RandevuFormModel { EvcilHayvanId = hayvanId, Tarih = DateOnly.FromDateTime(DateTime.Today.AddDays(1)) };
        await ListeleriDoldur(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = Roller.Uye + "," + Roller.Admin)]
    public async Task<IActionResult> Create(RandevuFormModel model)
    {
        if (ModelState.IsValid)
        {
            var baslangic = model.Tarih!.Value.ToDateTime(model.Saat!.Value);
            var sonuc = await _randevuServisi.OlusturAsync(User, model.EvcilHayvanId!.Value, model.HizmetId!.Value, model.VeterinerId!.Value, baslangic);
            if (sonuc.Basarili)
            {
                TempData["Mesaj"] = sonuc.Mesaj;
                return RedirectToAction(nameof(Details), new { id = sonuc.Randevu!.Id });
            }
            // Cakisma veya musaitlik hatasi: kullanici uyarilir
            ModelState.AddModelError(string.Empty, sonuc.Mesaj);
        }

        await ListeleriDoldur(model);
        return View(model);
    }

    // Formdaki "uygun saatler" listesi icin JSON (JavaScript ile cagrilir)
    [HttpGet]
    public async Task<IActionResult> UygunSaatler(int hizmetId, DateOnly tarih, int? veterinerId)
    {
        var saatler = await _randevuServisi.UygunSaatlerAsync(hizmetId, tarih, veterinerId);
        return Json(saatler.Select(s => new
        {
            veterinerId = s.VeterinerId,
            veteriner = s.VeterinerAdi,
            saat = s.Baslangic.ToString("HH:mm"),
            bitis = s.Bitis.ToString("HH:mm")
        }));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = Roller.Admin + "," + Roller.Veteriner)]
    public Task<IActionResult> Onayla(int id) => DurumDegistir(id, RandevuDurumu.Onaylandi);

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = Roller.Admin + "," + Roller.Veteriner)]
    public Task<IActionResult> Reddet(int id) => DurumDegistir(id, RandevuDurumu.Reddedildi);

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> IptalEt(int id) => DurumDegistir(id, RandevuDurumu.IptalEdildi);

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = Roller.Admin + "," + Roller.Veteriner)]
    public Task<IActionResult> Tamamla(int id, string? muayeneNotu) => DurumDegistir(id, RandevuDurumu.Tamamlandi, muayeneNotu);

    private async Task<IActionResult> DurumDegistir(int id, RandevuDurumu durum, string? not = null)
    {
        var sonuc = await _randevuServisi.DurumDegistirAsync(User, id, durum, not);
        if (!sonuc.Basarili && sonuc.Mesaj == "Randevu bulunamadı.")
            return NotFound();

        TempData[sonuc.Basarili ? "Mesaj" : "Hata"] = sonuc.Mesaj;
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task ListeleriDoldur(RandevuFormModel model)
    {
        model.Hayvanlar = await _erisim.GorulebilirHayvanlar(User)
            .AsNoTracking()
            .OrderBy(h => h.Ad)
            .Select(h => new SelectListItem(h.Ad + " (" + h.Tur + ")", h.Id.ToString()))
            .ToListAsync();
        model.Hizmetler = await _db.Hizmetler
            .AsNoTracking()
            .OrderBy(h => h.Ad)
            .Select(h => new SelectListItem(h.Ad + " - " + h.SureDakika + " dk - " + h.Ucret + " ₺", h.Id.ToString()))
            .ToListAsync();
        model.Veterinerler = await _db.Veterinerler
            .AsNoTracking()
            .OrderBy(v => v.Ad)
            .Select(v => new SelectListItem(v.Ad + " " + v.Soyad + " (" + v.UzmanlikAlani + ")", v.Id.ToString()))
            .ToListAsync();
    }
}
