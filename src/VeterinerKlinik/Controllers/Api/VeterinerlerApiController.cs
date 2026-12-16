using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Data;
using VeterinerKlinik.Dtos;
using VeterinerKlinik.Models;
using VeterinerKlinik.Services;

namespace VeterinerKlinik.Controllers.Api;

[ApiController]
[Route("api/veterinerler")]
[Produces("application/json")]
public class VeterinerlerApiController : ControllerBase
{
    private readonly UygulamaDbContext _db;
    private readonly RandevuServisi _randevuServisi;

    public VeterinerlerApiController(UygulamaDbContext db, RandevuServisi randevuServisi)
    {
        _db = db;
        _randevuServisi = randevuServisi;
    }

    // GET api/veterinerler?uzmanlik=Cerrahi
    // Tum veteriner hekimleri listeler (istege bagli uzmanlik filtresi)
    [HttpGet]
    public async Task<ActionResult<List<VeterinerDto>>> Listele(string? uzmanlik) =>
        Ok(await VeterinerleriGetir(uzmanlik, null));

    // GET api/veterinerler/5
    [HttpGet("{id:int}")]
    public async Task<ActionResult<VeterinerDto>> Getir(int id)
    {
        var veteriner = (await VeterinerleriGetir(null, id)).FirstOrDefault();
        return veteriner is null ? NotFound(new HataDto($"{id} numaralı veteriner bulunamadı.")) : Ok(veteriner);
    }

    private async Task<List<VeterinerDto>> VeterinerleriGetir(string? uzmanlik, int? id)
    {
        var sorgu = _db.Veterinerler.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(uzmanlik))
            sorgu = sorgu.Where(v => v.UzmanlikAlani.Contains(uzmanlik));
        if (id is not null)
            sorgu = sorgu.Where(v => v.Id == id);

        var veterinerler = await sorgu
            .OrderBy(v => v.Ad).ThenBy(v => v.Soyad)
            .Select(v => new
            {
                v.Id,
                AdSoyad = v.Ad + " " + v.Soyad,
                v.UzmanlikAlani,
                Hizmetler = v.Hizmetler.OrderBy(h => h.Ad).Select(h => new HizmetDto(h.Id, h.Ad, h.SureDakika, h.Ucret)).ToList(),
                Saatler = v.MusaitlikSaatleri.ToList()
            })
            .ToListAsync();

        // Gun adlari Turkceye cevrilir (bu kisim bellekte yapilir)
        return veterinerler.Select(v => new VeterinerDto(
            v.Id, v.AdSoyad, v.UzmanlikAlani, v.Hizmetler,
            v.Saatler
                .OrderBy(m => Array.IndexOf(GunAdlari.HaftaSirasi, m.Gun)).ThenBy(m => m.BaslangicSaati)
                .Select(m => new MusaitlikDto(GunAdlari.Turkce(m.Gun), m.BaslangicSaati.ToString("HH:mm"), m.BitisSaati.ToString("HH:mm")))
                .ToList())).ToList();
    }

    // GET api/veterinerler/uygun?tarih=2026-12-20&hizmetId=1
    // Belirli bir tarihte, secilen hizmet icin bos saati olan hekimleri getirir
    [HttpGet("uygun")]
    public async Task<ActionResult<List<UygunHekimDto>>> UygunHekimler([FromQuery] DateOnly? tarih, [FromQuery] int? hizmetId)
    {
        if (tarih is null || hizmetId is null)
            return BadRequest(new HataDto("tarih (yyyy-MM-dd) ve hizmetId parametreleri zorunludur."));
        if (tarih < DateOnly.FromDateTime(DateTime.Today))
            return BadRequest(new HataDto("Geçmiş bir tarih için sorgu yapılamaz."));
        if (!await _db.Hizmetler.AnyAsync(h => h.Id == hizmetId))
            return NotFound(new HataDto($"{hizmetId} numaralı hizmet bulunamadı."));

        var saatler = await _randevuServisi.UygunSaatlerAsync(hizmetId.Value, tarih.Value);
        var uzmanliklar = await _db.Veterinerler.AsNoTracking().ToDictionaryAsync(v => v.Id, v => v.UzmanlikAlani);

        var sonuc = saatler
            .GroupBy(s => new { s.VeterinerId, s.VeterinerAdi })
            .Select(g => new UygunHekimDto(
                g.Key.VeterinerId,
                g.Key.VeterinerAdi,
                uzmanliklar.GetValueOrDefault(g.Key.VeterinerId, ""),
                g.Select(s => s.Baslangic.ToString("HH:mm")).ToList()))
            .OrderBy(h => h.AdSoyad)
            .ToList();
        return Ok(sonuc);
    }
}
