using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Data;
using VeterinerKlinik.Models;
using VeterinerKlinik.Services;

namespace VeterinerKlinik.Controllers;

// Asi kayitlari her zaman bir hayvana baglidir. Hayvana erisebilen kullanici
// (sahibi, Veteriner, Admin) asi kayitlarini yonetebilir.
[Authorize]
public class AsiKayitlariController : Controller
{
    private readonly UygulamaDbContext _db;
    private readonly ErisimServisi _erisim;

    public AsiKayitlariController(UygulamaDbContext db, ErisimServisi erisim)
    {
        _db = db;
        _erisim = erisim;
    }

    // Tum gorulebilir hayvanlarin yaklasan asilari
    public async Task<IActionResult> Index()
    {
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        var hayvanIdleri = _erisim.GorulebilirHayvanlar(User).Select(h => h.Id);
        var kayitlar = await _db.AsiKayitlari
            .AsNoTracking()
            .Include(a => a.EvcilHayvan)
            .Where(a => hayvanIdleri.Contains(a.EvcilHayvanId))
            .OrderBy(a => a.SonrakiDozTarihi == null)
            .ThenBy(a => a.SonrakiDozTarihi)
            .ThenByDescending(a => a.YapildigiTarih)
            .ToListAsync();
        ViewBag.Bugun = bugun;
        return View(kayitlar);
    }

    public async Task<IActionResult> Create(int hayvanId)
    {
        var hayvan = await _erisim.GorulebilirHayvanlar(User).AsNoTracking().FirstOrDefaultAsync(h => h.Id == hayvanId);
        if (hayvan is null)
            return NotFound();

        ViewBag.HayvanAdi = hayvan.Ad;
        return View(new AsiKaydi
        {
            EvcilHayvanId = hayvanId,
            YapildigiTarih = DateOnly.FromDateTime(DateTime.Today)
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("EvcilHayvanId,AsiAdi,YapildigiTarih,SonrakiDozTarihi")] AsiKaydi kayit)
    {
        var hayvan = await _erisim.GorulebilirHayvanlar(User).AsNoTracking().FirstOrDefaultAsync(h => h.Id == kayit.EvcilHayvanId);
        if (hayvan is null)
            return NotFound();

        TarihleriDogrula(kayit);
        if (!ModelState.IsValid)
        {
            ViewBag.HayvanAdi = hayvan.Ad;
            return View(kayit);
        }

        _db.AsiKayitlari.Add(kayit);
        await _db.SaveChangesAsync();
        TempData["Mesaj"] = $"{hayvan.Ad} için {kayit.AsiAdi} kaydı eklendi.";
        return RedirectToAction("Details", "EvcilHayvanlar", new { id = kayit.EvcilHayvanId });
    }

    public async Task<IActionResult> Edit(int id)
    {
        var kayit = await ErisilebilirKayit(id);
        if (kayit is null)
            return NotFound();

        ViewBag.HayvanAdi = kayit.EvcilHayvan!.Ad;
        return View(kayit);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("Id,AsiAdi,YapildigiTarih,SonrakiDozTarihi")] AsiKaydi form)
    {
        if (id != form.Id)
            return BadRequest();

        var kayit = await ErisilebilirKayit(id);
        if (kayit is null)
            return NotFound();

        TarihleriDogrula(form);
        if (!ModelState.IsValid)
        {
            form.EvcilHayvanId = kayit.EvcilHayvanId;
            ViewBag.HayvanAdi = kayit.EvcilHayvan!.Ad;
            return View(form);
        }

        kayit.AsiAdi = form.AsiAdi;
        kayit.YapildigiTarih = form.YapildigiTarih;
        kayit.SonrakiDozTarihi = form.SonrakiDozTarihi;
        await _db.SaveChangesAsync();
        TempData["Mesaj"] = "Aşı kaydı güncellendi.";
        return RedirectToAction("Details", "EvcilHayvanlar", new { id = kayit.EvcilHayvanId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var kayit = await ErisilebilirKayit(id);
        if (kayit is null)
            return NotFound();

        _db.AsiKayitlari.Remove(kayit);
        await _db.SaveChangesAsync();
        TempData["Mesaj"] = "Aşı kaydı silindi.";
        return RedirectToAction("Details", "EvcilHayvanlar", new { id = kayit.EvcilHayvanId });
    }

    private async Task<AsiKaydi?> ErisilebilirKayit(int id)
    {
        var hayvanIdleri = _erisim.GorulebilirHayvanlar(User).Select(h => h.Id);
        return await _db.AsiKayitlari
            .Include(a => a.EvcilHayvan)
            .FirstOrDefaultAsync(a => a.Id == id && hayvanIdleri.Contains(a.EvcilHayvanId));
    }

    private void TarihleriDogrula(AsiKaydi kayit)
    {
        if (kayit.YapildigiTarih > DateOnly.FromDateTime(DateTime.Today))
            ModelState.AddModelError(nameof(kayit.YapildigiTarih), "Yapıldığı tarih gelecekte olamaz.");
        if (kayit.SonrakiDozTarihi is { } sonraki && sonraki <= kayit.YapildigiTarih)
            ModelState.AddModelError(nameof(kayit.SonrakiDozTarihi), "Sonraki doz, yapıldığı tarihten sonra olmalıdır.");
    }
}
