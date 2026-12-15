using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Data;
using VeterinerKlinik.Models;
using VeterinerKlinik.ViewModels;

namespace VeterinerKlinik.Controllers;

// Veteriner hekimler: listeyi herkes gorur, yonetim yalnizca Admin.
[Authorize(Roles = Roller.Admin)]
public class VeterinerlerController : Controller
{
    private readonly UygulamaDbContext _db;
    private readonly UserManager<Kullanici> _kullaniciYoneticisi;

    public VeterinerlerController(UygulamaDbContext db, UserManager<Kullanici> kullaniciYoneticisi)
    {
        _db = db;
        _kullaniciYoneticisi = kullaniciYoneticisi;
    }

    [AllowAnonymous]
    public async Task<IActionResult> Index()
    {
        var veterinerler = await _db.Veterinerler
            .AsNoTracking()
            .Include(v => v.Hizmetler)
            .OrderBy(v => v.Ad).ThenBy(v => v.Soyad)
            .ToListAsync();
        return View(veterinerler);
    }

    [AllowAnonymous]
    public async Task<IActionResult> Details(int id)
    {
        var veteriner = await _db.Veterinerler
            .AsNoTracking()
            .Include(v => v.Hizmetler)
            .Include(v => v.MusaitlikSaatleri)
            .FirstOrDefaultAsync(v => v.Id == id);
        return veteriner is null ? NotFound() : View(veteriner);
    }

    public async Task<IActionResult> Create()
    {
        var model = new VeterinerFormModel();
        await HizmetListesiniDoldur(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(VeterinerFormModel model)
    {
        // E-posta girildiyse sifre de zorunlu
        if (!string.IsNullOrWhiteSpace(model.Eposta) && string.IsNullOrWhiteSpace(model.Sifre))
            ModelState.AddModelError(nameof(model.Sifre), "Hesap açmak için şifre girin.");

        if (!ModelState.IsValid)
        {
            await HizmetListesiniDoldur(model);
            return View(model);
        }

        var veteriner = new Veteriner
        {
            Ad = model.Ad,
            Soyad = model.Soyad,
            UzmanlikAlani = model.UzmanlikAlani,
            Telefon = model.Telefon,
            Hizmetler = await _db.Hizmetler.Where(h => model.SeciliHizmetIdleri.Contains(h.Id)).ToListAsync()
        };

        // Istege bagli: veterinere Veteriner rolunde giris hesabi ac
        if (!string.IsNullOrWhiteSpace(model.Eposta))
        {
            var kullanici = new Kullanici
            {
                UserName = model.Eposta,
                Email = model.Eposta,
                EmailConfirmed = true,
                Ad = model.Ad,
                Soyad = model.Soyad
            };
            var sonuc = await _kullaniciYoneticisi.CreateAsync(kullanici, model.Sifre!);
            if (!sonuc.Succeeded)
            {
                foreach (var hata in sonuc.Errors)
                    ModelState.AddModelError(nameof(model.Eposta), hata.Description);
                await HizmetListesiniDoldur(model);
                return View(model);
            }
            await _kullaniciYoneticisi.AddToRoleAsync(kullanici, Roller.Veteriner);
            veteriner.KullaniciId = kullanici.Id;
        }

        _db.Veterinerler.Add(veteriner);
        await _db.SaveChangesAsync();
        TempData["Mesaj"] = $"{veteriner.AdSoyad} eklendi.";
        return RedirectToAction(nameof(Musaitlik), new { id = veteriner.Id });
    }

    public async Task<IActionResult> Edit(int id)
    {
        var veteriner = await _db.Veterinerler
            .AsNoTracking()
            .Include(v => v.Hizmetler)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (veteriner is null)
            return NotFound();

        var model = new VeterinerFormModel
        {
            Id = veteriner.Id,
            Ad = veteriner.Ad,
            Soyad = veteriner.Soyad,
            UzmanlikAlani = veteriner.UzmanlikAlani,
            Telefon = veteriner.Telefon,
            SeciliHizmetIdleri = veteriner.Hizmetler.Select(h => h.Id).ToList(),
            HesabiVar = veteriner.KullaniciId != null
        };
        await HizmetListesiniDoldur(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, VeterinerFormModel model)
    {
        if (id != model.Id)
            return BadRequest();

        // Duzenlemede hesap alanlari kullanilmaz
        ModelState.Remove(nameof(model.Eposta));
        ModelState.Remove(nameof(model.Sifre));

        var veteriner = await _db.Veterinerler
            .Include(v => v.Hizmetler)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (veteriner is null)
            return NotFound();

        if (!ModelState.IsValid)
        {
            model.HesabiVar = veteriner.KullaniciId != null;
            await HizmetListesiniDoldur(model);
            return View(model);
        }

        veteriner.Ad = model.Ad;
        veteriner.Soyad = model.Soyad;
        veteriner.UzmanlikAlani = model.UzmanlikAlani;
        veteriner.Telefon = model.Telefon;

        // Coka cok iliskiyi yeniden kur
        veteriner.Hizmetler.Clear();
        var secilenler = await _db.Hizmetler.Where(h => model.SeciliHizmetIdleri.Contains(h.Id)).ToListAsync();
        foreach (var h in secilenler)
            veteriner.Hizmetler.Add(h);

        await _db.SaveChangesAsync();
        TempData["Mesaj"] = $"{veteriner.AdSoyad} güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Delete(int id)
    {
        var veteriner = await _db.Veterinerler.AsNoTracking().FirstOrDefaultAsync(v => v.Id == id);
        if (veteriner is null)
            return NotFound();

        ViewBag.RandevuSayisi = await _db.Randevular.CountAsync(r => r.VeterinerId == id);
        return View(veteriner);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var veteriner = await _db.Veterinerler.FindAsync(id);
        if (veteriner is null)
            return NotFound();

        if (await _db.Randevular.AnyAsync(r => r.VeterinerId == id))
        {
            TempData["Hata"] = $"{veteriner.AdSoyad} adına randevular olduğu için silinemez.";
            return RedirectToAction(nameof(Index));
        }

        var kullaniciId = veteriner.KullaniciId;
        _db.Veterinerler.Remove(veteriner);
        await _db.SaveChangesAsync();

        // Veterinerin giris hesabi da kaldirilir
        if (kullaniciId != null && await _kullaniciYoneticisi.FindByIdAsync(kullaniciId) is { } kullanici)
            await _kullaniciYoneticisi.DeleteAsync(kullanici);

        TempData["Mesaj"] = $"{veteriner.AdSoyad} silindi.";
        return RedirectToAction(nameof(Index));
    }

    // ---- Musaitlik saatleri ----

    public async Task<IActionResult> Musaitlik(int id)
    {
        var veteriner = await _db.Veterinerler.AsNoTracking().FirstOrDefaultAsync(v => v.Id == id);
        if (veteriner is null)
            return NotFound();

        var model = new MusaitlikFormModel { VeterinerId = id, VeterinerAdi = veteriner.AdSoyad };
        await MevcutSaatleriDoldur(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MusaitlikEkle(MusaitlikFormModel model)
    {
        var veteriner = await _db.Veterinerler.AsNoTracking().FirstOrDefaultAsync(v => v.Id == model.VeterinerId);
        if (veteriner is null)
            return NotFound();
        model.VeterinerAdi = veteriner.AdSoyad;

        if (model.BitisSaati <= model.BaslangicSaati)
            ModelState.AddModelError(nameof(model.BitisSaati), "Bitiş saati başlangıçtan sonra olmalıdır.");

        // Ayni gun icinde cakisan aralik olmamali
        var cakisma = await _db.MusaitlikSaatleri.AnyAsync(m =>
            m.VeterinerId == model.VeterinerId &&
            m.Gun == model.Gun &&
            m.BaslangicSaati < model.BitisSaati &&
            model.BaslangicSaati < m.BitisSaati);
        if (cakisma)
            ModelState.AddModelError(string.Empty, $"{GunAdlari.Turkce(model.Gun)} günü bu saatlerle çakışan bir aralık zaten var.");

        if (!ModelState.IsValid)
        {
            await MevcutSaatleriDoldur(model);
            return View(nameof(Musaitlik), model);
        }

        _db.MusaitlikSaatleri.Add(new MusaitlikSaati
        {
            VeterinerId = model.VeterinerId,
            Gun = model.Gun,
            BaslangicSaati = model.BaslangicSaati,
            BitisSaati = model.BitisSaati
        });
        await _db.SaveChangesAsync();
        TempData["Mesaj"] = "Müsaitlik saati eklendi.";
        return RedirectToAction(nameof(Musaitlik), new { id = model.VeterinerId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MusaitlikSil(int id)
    {
        var saat = await _db.MusaitlikSaatleri.FindAsync(id);
        if (saat is null)
            return NotFound();

        _db.MusaitlikSaatleri.Remove(saat);
        await _db.SaveChangesAsync();
        TempData["Mesaj"] = "Müsaitlik saati silindi.";
        return RedirectToAction(nameof(Musaitlik), new { id = saat.VeterinerId });
    }

    private async Task HizmetListesiniDoldur(VeterinerFormModel model)
    {
        model.Hizmetler = await _db.Hizmetler
            .AsNoTracking()
            .OrderBy(h => h.Ad)
            .Select(h => new SelectListItem
            {
                Value = h.Id.ToString(),
                Text = h.Ad,
                Selected = model.SeciliHizmetIdleri.Contains(h.Id)
            })
            .ToListAsync();
    }

    private async Task MevcutSaatleriDoldur(MusaitlikFormModel model)
    {
        var saatler = await _db.MusaitlikSaatleri
            .AsNoTracking()
            .Where(m => m.VeterinerId == model.VeterinerId)
            .ToListAsync();
        // Pazartesiden baslayarak sirala
        model.MevcutSaatler = saatler
            .OrderBy(m => Array.IndexOf(GunAdlari.HaftaSirasi, m.Gun))
            .ThenBy(m => m.BaslangicSaati)
            .ToList();
    }
}
