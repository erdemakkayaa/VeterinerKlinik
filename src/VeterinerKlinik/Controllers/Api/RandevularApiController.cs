using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Dtos;
using VeterinerKlinik.Models;
using VeterinerKlinik.Services;

namespace VeterinerKlinik.Controllers.Api;

[ApiController]
[Route("api/randevular")]
[Produces("application/json")]
[Authorize]
public class RandevularApiController : ControllerBase
{
    private readonly RandevuServisi _randevuServisi;

    public RandevularApiController(RandevuServisi randevuServisi)
    {
        _randevuServisi = randevuServisi;
    }

    // GET api/randevular?durum=Bekliyor
    [HttpGet]
    public async Task<ActionResult<List<RandevuDto>>> Listele(RandevuDurumu? durum)
    {
        var sorgu = _randevuServisi.GorulebilirRandevular(User).AsNoTracking();
        if (durum is not null)
            sorgu = sorgu.Where(r => r.Durum == durum);

        var liste = await sorgu
            .OrderByDescending(r => r.BaslangicZamani)
            .Select(r => new { r.Id, Hayvan = r.EvcilHayvan!.Ad, Hizmet = r.Hizmet!.Ad, Veteriner = r.Veteriner!.Ad + " " + r.Veteriner.Soyad, r.BaslangicZamani, r.SureDakika, r.Ucret, r.Durum })
            .ToListAsync();
        return Ok(liste.Select(r => new RandevuDto(r.Id, r.Hayvan, r.Hizmet, r.Veteriner, r.BaslangicZamani,
            r.BaslangicZamani.AddMinutes(r.SureDakika), r.Ucret, RandevuServisi.DurumAdi(r.Durum))).ToList());
    }

    // GET api/randevular/5
    [HttpGet("{id:int}")]
    public async Task<ActionResult<RandevuDto>> Getir(int id)
    {
        var r = await _randevuServisi.GorulebilirRandevular(User).AsNoTracking()
            .Include(x => x.EvcilHayvan).Include(x => x.Hizmet).Include(x => x.Veteriner)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (r is null)
            return NotFound(new HataDto($"{id} numaralı randevu bulunamadı."));
        return Ok(Donustur(r));
    }

    // POST api/randevular  -> 201 Created (Bekliyor durumunda) veya 400 (cakisma vb. nedeniyle)
    [HttpPost]
    [Authorize(Roles = Roller.Uye + "," + Roller.Admin)]
    public async Task<ActionResult<RandevuDto>> Olustur(RandevuOlusturDto dto)
    {
        var sonuc = await _randevuServisi.OlusturAsync(User, dto.EvcilHayvanId!.Value, dto.HizmetId!.Value, dto.VeterinerId!.Value, dto.Baslangic!.Value);
        if (!sonuc.Basarili)
            return BadRequest(new HataDto(sonuc.Mesaj));

        var olusan = await _randevuServisi.GorulebilirRandevular(User).AsNoTracking()
            .Include(x => x.EvcilHayvan).Include(x => x.Hizmet).Include(x => x.Veteriner)
            .FirstAsync(x => x.Id == sonuc.Randevu!.Id);
        return CreatedAtAction(nameof(Getir), new { id = olusan.Id }, Donustur(olusan));
    }

    private static RandevuDto Donustur(Randevu r) => new(r.Id, r.EvcilHayvan!.Ad, r.Hizmet!.Ad, r.Veteriner!.AdSoyad,
        r.BaslangicZamani, r.BitisZamani, r.Ucret, RandevuServisi.DurumAdi(r.Durum));
}
