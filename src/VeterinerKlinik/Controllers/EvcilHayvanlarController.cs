using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Data;
using VeterinerKlinik.Models;
using VeterinerKlinik.Services;
using VeterinerKlinik.ViewModels;

namespace VeterinerKlinik.Controllers;

// Evcil hayvanlar. Uye yalnizca kendi hayvanlarini gorur ve yonetir;
// adres cubugunda id degistirse bile baskasinin hayvanina ulasamaz (404 doner).
[Authorize]
public class EvcilHayvanlarController : Controller
{
    private static readonly string[] IzinliUzantilar = { ".jpg", ".jpeg", ".png", ".webp" };
    private const long MaksimumBoyut = 2 * 1024 * 1024;

    private readonly UygulamaDbContext _db;
    private readonly ErisimServisi _erisim;
    private readonly UserManager<Kullanici> _kullaniciYoneticisi;
    private readonly IWebHostEnvironment _ortam;

    public EvcilHayvanlarController(UygulamaDbContext db, ErisimServisi erisim,
        UserManager<Kullanici> kullaniciYoneticisi, IWebHostEnvironment ortam)
    {
        _db = db;
        _erisim = erisim;
        _kullaniciYoneticisi = kullaniciYoneticisi;
        _ortam = ortam;
    }

    private bool AdminMi => User.IsInRole(Roller.Admin);
    private bool VeterinerMi => User.IsInRole(Roller.Veteriner);

    public async Task<IActionResult> Index(string? arama)
    {
        var sorgu = _erisim.GorulebilirHayvanlar(User).AsNoTracking().Include(h => h.Sahip).AsQueryable();
        if (!string.IsNullOrWhiteSpace(arama))
            sorgu = sorgu.Where(h => h.Ad.Contains(arama) || h.Tur.Contains(arama) ||
                                     (h.Sahip != null && (h.Sahip.Ad + " " + h.Sahip.Soyad).Contains(arama)));

        ViewData["Arama"] = arama;
        return View(await sorgu.OrderBy(h => h.Ad).ToListAsync());
    }

    public async Task<IActionResult> Details(int id)
    {
        var hayvan = await _erisim.GorulebilirHayvanlar(User)
            .AsNoTracking()
            .Include(h => h.Sahip)
            .Include(h => h.AsiKayitlari)
            .Include(h => h.Randevular).ThenInclude(r => r.Hizmet)
            .Include(h => h.Randevular).ThenInclude(r => r.Veteriner)
            .FirstOrDefaultAsync(h => h.Id == id);
        return hayvan is null ? NotFound() : View(hayvan);
    }

    [Authorize(Roles = Roller.Uye + "," + Roller.Admin)]
    public async Task<IActionResult> Create()
    {
        var model = new EvcilHayvanFormModel();
        await SahipListesiniDoldur(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = Roller.Uye + "," + Roller.Admin)]
    public async Task<IActionResult> Create(EvcilHayvanFormModel model)
    {
        // Uye her zaman kendi adina ekler; formdan gelen SahipId yok sayilir
        var sahipId = AdminMi ? model.SahipId : ErisimServisi.KullaniciId(User);
        if (string.IsNullOrEmpty(sahipId) || await _kullaniciYoneticisi.FindByIdAsync(sahipId) is null)
            ModelState.AddModelError(nameof(model.SahipId), "Hayvanın sahibini seçin.");

        TarihVeFotografiDogrula(model);
        if (!ModelState.IsValid)
        {
            await SahipListesiniDoldur(model);
            return View(model);
        }

        var hayvan = new EvcilHayvan { SahipId = sahipId! };
        Doldur(hayvan, model);
        if (model.Fotograf is not null)
            hayvan.FotografYolu = await FotografiKaydet(model.Fotograf);

        _db.EvcilHayvanlar.Add(hayvan);
        await _db.SaveChangesAsync();
        TempData["Mesaj"] = $"{hayvan.Ad} eklendi.";
        return RedirectToAction(nameof(Details), new { id = hayvan.Id });
    }

    public async Task<IActionResult> Edit(int id)
    {
        var hayvan = await DuzenlenebilirHayvan(id);
        if (hayvan is null)
            return NotFound();

        var model = new EvcilHayvanFormModel
        {
            Id = hayvan.Id,
            Ad = hayvan.Ad,
            Tur = hayvan.Tur,
            Irk = hayvan.Irk,
            DogumTarihi = hayvan.DogumTarihi,
            Kilo = hayvan.Kilo,
            MevcutFotografYolu = hayvan.FotografYolu,
            SahipId = hayvan.SahipId
        };
        await SahipListesiniDoldur(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, EvcilHayvanFormModel model)
    {
        if (id != model.Id)
            return BadRequest();

        var hayvan = await DuzenlenebilirHayvan(id);
        if (hayvan is null)
            return NotFound();

        if (AdminMi && (string.IsNullOrEmpty(model.SahipId) || await _kullaniciYoneticisi.FindByIdAsync(model.SahipId) is null))
            ModelState.AddModelError(nameof(model.SahipId), "Hayvanın sahibini seçin.");

        TarihVeFotografiDogrula(model);
        if (!ModelState.IsValid)
        {
            model.MevcutFotografYolu = hayvan.FotografYolu;
            await SahipListesiniDoldur(model);
            return View(model);
        }

        Doldur(hayvan, model);
        if (AdminMi)
            hayvan.SahipId = model.SahipId!;
        if (model.Fotograf is not null)
        {
            FotografiSil(hayvan.FotografYolu);
            hayvan.FotografYolu = await FotografiKaydet(model.Fotograf);
        }

        await _db.SaveChangesAsync();
        TempData["Mesaj"] = $"{hayvan.Ad} güncellendi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    public async Task<IActionResult> Delete(int id)
    {
        var hayvan = await DuzenlenebilirHayvan(id);
        if (hayvan is null)
            return NotFound();

        ViewBag.RandevuSayisi = await _db.Randevular.CountAsync(r => r.EvcilHayvanId == id);
        return View(hayvan);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var hayvan = await DuzenlenebilirHayvan(id);
        if (hayvan is null)
            return NotFound();

        if (await _db.Randevular.AnyAsync(r => r.EvcilHayvanId == id))
        {
            TempData["Hata"] = $"{hayvan.Ad} adına randevular olduğu için silinemez.";
            return RedirectToAction(nameof(Index));
        }

        FotografiSil(hayvan.FotografYolu);
        _db.EvcilHayvanlar.Remove(hayvan); // asi kayitlari cascade ile silinir
        await _db.SaveChangesAsync();
        TempData["Mesaj"] = $"{hayvan.Ad} silindi.";
        return RedirectToAction(nameof(Index));
    }

    // Duzenleme/silme: Admin her hayvani, Uye yalnizca kendisininkini. Veteriner yalnizca goruntuler.
    private async Task<EvcilHayvan?> DuzenlenebilirHayvan(int id)
    {
        if (VeterinerMi && !AdminMi)
            return null;
        return await _erisim.GorulebilirHayvanlar(User).FirstOrDefaultAsync(h => h.Id == id);
    }

    private static void Doldur(EvcilHayvan hayvan, EvcilHayvanFormModel model)
    {
        hayvan.Ad = model.Ad;
        hayvan.Tur = model.Tur;
        hayvan.Irk = model.Irk;
        hayvan.DogumTarihi = model.DogumTarihi;
        hayvan.Kilo = model.Kilo;
    }

    private void TarihVeFotografiDogrula(EvcilHayvanFormModel model)
    {
        if (model.DogumTarihi > DateOnly.FromDateTime(DateTime.Today))
            ModelState.AddModelError(nameof(model.DogumTarihi), "Doğum tarihi gelecekte olamaz.");

        if (model.Fotograf is null)
            return;
        var uzanti = Path.GetExtension(model.Fotograf.FileName).ToLowerInvariant();
        if (!IzinliUzantilar.Contains(uzanti))
            ModelState.AddModelError(nameof(model.Fotograf), "Yalnızca jpg, png veya webp yüklenebilir.");
        if (model.Fotograf.Length > MaksimumBoyut)
            ModelState.AddModelError(nameof(model.Fotograf), "Fotoğraf en fazla 2 MB olabilir.");
    }

    // Dosya adi kullanicidan alinmaz; rastgele ad verilir (dosya yolu saldirilarina karsi)
    private async Task<string> FotografiKaydet(IFormFile dosya)
    {
        var klasor = Path.Combine(_ortam.WebRootPath, "uploads", "hayvanlar");
        Directory.CreateDirectory(klasor);
        var ad = $"{Guid.NewGuid():N}{Path.GetExtension(dosya.FileName).ToLowerInvariant()}";
        await using var akis = System.IO.File.Create(Path.Combine(klasor, ad));
        await dosya.CopyToAsync(akis);
        return $"/uploads/hayvanlar/{ad}";
    }

    private void FotografiSil(string? yol)
    {
        if (string.IsNullOrEmpty(yol))
            return;
        var tamYol = Path.Combine(_ortam.WebRootPath, yol.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
        if (System.IO.File.Exists(tamYol))
            System.IO.File.Delete(tamYol);
    }

    private async Task SahipListesiniDoldur(EvcilHayvanFormModel model)
    {
        if (!AdminMi)
            return;
        var uyeler = await _kullaniciYoneticisi.GetUsersInRoleAsync(Roller.Uye);
        model.Sahipler = uyeler
            .OrderBy(u => u.Ad).ThenBy(u => u.Soyad)
            .Select(u => new SelectListItem($"{u.Ad} {u.Soyad} ({u.Email})", u.Id, u.Id == model.SahipId))
            .ToList();
    }
}
