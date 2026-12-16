using VeterinerKlinik.Dtos;
using VeterinerKlinik.Models;

namespace VeterinerKlinik.Services;

// Bir hayvanin asi kayitlarini "gecmis" ve "yaklasan" olarak ayirir (API ve MCP ortak)
public static class AsiTakvimi
{
    public static AsiGecmisiDto Olustur(EvcilHayvan hayvan)
    {
        var bugun = DateOnly.FromDateTime(DateTime.Today);

        var gecmis = hayvan.AsiKayitlari
            .OrderByDescending(a => a.YapildigiTarih)
            .Select(a => Donustur(a, bugun))
            .ToList();

        // Her asinin en son kaydindaki sonraki doz tarihi "yaklasan" asidir
        var yaklasan = hayvan.AsiKayitlari
            .GroupBy(a => a.AsiAdi)
            .Select(g => g.OrderByDescending(a => a.YapildigiTarih).First())
            .Where(a => a.SonrakiDozTarihi is not null)
            .OrderBy(a => a.SonrakiDozTarihi)
            .Select(a => Donustur(a, bugun))
            .ToList();

        return new AsiGecmisiDto(hayvan.Id, hayvan.Ad, hayvan.Tur, gecmis, yaklasan);
    }

    private static AsiDto Donustur(AsiKaydi a, DateOnly bugun) => new(
        a.Id, a.AsiAdi, a.YapildigiTarih, a.SonrakiDozTarihi,
        a.SonrakiDozTarihi is { } s ? s.DayNumber - bugun.DayNumber : null);
}
