using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Data;
using VeterinerKlinik.Dtos;
using VeterinerKlinik.Models;

namespace VeterinerKlinik.Services;

// Hizmet turune gore randevu sayisi ve ciro raporu (Admin paneli ve API ortak kullanir)
public class RaporServisi
{
    private readonly UygulamaDbContext _db;

    public RaporServisi(UygulamaDbContext db)
    {
        _db = db;
    }

    public async Task<CiroRaporuDto> HizmetCiroRaporuAsync(DateOnly? baslangic = null, DateOnly? bitis = null)
    {
        var sorgu = _db.Randevular.AsNoTracking()
            .Where(r => r.Durum != RandevuDurumu.Reddedildi && r.Durum != RandevuDurumu.IptalEdildi);

        if (baslangic is { } b)
        {
            var bas = b.ToDateTime(TimeOnly.MinValue);
            sorgu = sorgu.Where(r => r.BaslangicZamani >= bas);
        }
        if (bitis is { } s)
        {
            var son = s.ToDateTime(TimeOnly.MinValue).AddDays(1);
            sorgu = sorgu.Where(r => r.BaslangicZamani < son);
        }

        // LINQ GroupBy: veritabaninda hizmet bazinda gruplanir; ciro yalnizca tamamlanan randevulardan hesaplanir
        var satirlar = await sorgu
            .GroupBy(r => new { r.HizmetId, r.Hizmet!.Ad })
            .Select(g => new HizmetRaporDto(
                g.Key.HizmetId,
                g.Key.Ad,
                g.Count(),
                g.Count(r => r.Durum == RandevuDurumu.Tamamlandi),
                g.Where(r => r.Durum == RandevuDurumu.Tamamlandi).Sum(r => (decimal?)r.Ucret) ?? 0))
            .ToListAsync();

        satirlar = satirlar.OrderByDescending(x => x.Ciro).ThenByDescending(x => x.RandevuSayisi).ToList();
        return new CiroRaporuDto(baslangic, bitis, satirlar.Sum(x => x.RandevuSayisi), satirlar.Sum(x => x.Ciro), satirlar);
    }
}
