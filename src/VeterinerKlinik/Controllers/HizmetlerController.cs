using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Data;
using VeterinerKlinik.Models;

namespace VeterinerKlinik.Controllers;

// Klinik hizmetleri: herkes listeyi gorebilir, ekleme/duzenleme/silme yalnizca Admin.
[Authorize(Roles = Roller.Admin)]
public class HizmetlerController : Controller
{
    private readonly UygulamaDbContext _db;

    public HizmetlerController(UygulamaDbContext db)
    {
        _db = db;
    }

    [AllowAnonymous]
    public async Task<IActionResult> Index()
    {
        var hizmetler = await _db.Hizmetler
            .AsNoTracking()
            .OrderBy(h => h.Ad)
            .ToListAsync();
        return View(hizmetler);
    }

    [AllowAnonymous]
    public async Task<IActionResult> Details(int id)
    {
        var hizmet = await _db.Hizmetler
            .AsNoTracking()
            .Include(h => h.Veterinerler)
            .FirstOrDefaultAsync(h => h.Id == id);
        return hizmet is null ? NotFound() : View(hizmet);
    }

    public IActionResult Create() => View(new Hizmet { SureDakika = 30 });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("Ad,Aciklama,SureDakika,Ucret")] Hizmet hizmet)
    {
        if (!ModelState.IsValid)
            return View(hizmet);

        _db.Hizmetler.Add(hizmet);
        await _db.SaveChangesAsync();
        TempData["Mesaj"] = $"\"{hizmet.Ad}\" hizmeti eklendi.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var hizmet = await _db.Hizmetler.FindAsync(id);
        return hizmet is null ? NotFound() : View(hizmet);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("Id,Ad,Aciklama,SureDakika,Ucret")] Hizmet hizmet)
    {
        if (id != hizmet.Id)
            return BadRequest();
        if (!ModelState.IsValid)
            return View(hizmet);

        var mevcut = await _db.Hizmetler.FindAsync(id);
        if (mevcut is null)
            return NotFound();

        mevcut.Ad = hizmet.Ad;
        mevcut.Aciklama = hizmet.Aciklama;
        mevcut.SureDakika = hizmet.SureDakika;
        mevcut.Ucret = hizmet.Ucret;
        await _db.SaveChangesAsync();
        TempData["Mesaj"] = $"\"{mevcut.Ad}\" hizmeti güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Delete(int id)
    {
        var hizmet = await _db.Hizmetler.AsNoTracking().FirstOrDefaultAsync(h => h.Id == id);
        if (hizmet is null)
            return NotFound();

        ViewBag.RandevuSayisi = await _db.Randevular.CountAsync(r => r.HizmetId == id);
        return View(hizmet);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var hizmet = await _db.Hizmetler.FindAsync(id);
        if (hizmet is null)
            return NotFound();

        // Randevusu olan hizmet silinemez; gecmis randevu kayitlari bozulmasin
        if (await _db.Randevular.AnyAsync(r => r.HizmetId == id))
        {
            TempData["Hata"] = $"\"{hizmet.Ad}\" hizmetine ait randevular olduğu için silinemez.";
            return RedirectToAction(nameof(Index));
        }

        _db.Hizmetler.Remove(hizmet);
        await _db.SaveChangesAsync();
        TempData["Mesaj"] = $"\"{hizmet.Ad}\" hizmeti silindi.";
        return RedirectToAction(nameof(Index));
    }
}
