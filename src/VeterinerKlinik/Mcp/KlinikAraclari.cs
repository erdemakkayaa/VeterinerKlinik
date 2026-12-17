using System.ComponentModel;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Server;
using VeterinerKlinik.Data;
using VeterinerKlinik.Models;
using VeterinerKlinik.Services;

namespace VeterinerKlinik.Mcp;

// MCP (Model Context Protocol) araclari: bir yapay zeka asistani bu metotlari arac olarak cagirir.
// Is kurallari MVC ve REST API ile ayni servislerden (RandevuServisi, ErisimServisi) gelir;
// burada yalnizca giris/cikis bicimi (metin) hazirlanir.
// Yetki: /mcp uc noktasi giris yapmis kullanici ister; hangi kaydi gorebilecegi kullanicinin rolune gore belirlenir.
[McpServerToolType]
public class KlinikAraclari
{
    private readonly UygulamaDbContext _db;
    private readonly RandevuServisi _randevuServisi;
    private readonly ErisimServisi _erisim;
    private readonly ClaimsPrincipal _kullanici;

    public KlinikAraclari(UygulamaDbContext db, RandevuServisi randevuServisi, ErisimServisi erisim, IHttpContextAccessor http)
    {
        _db = db;
        _randevuServisi = randevuServisi;
        _erisim = erisim;
        _kullanici = http.HttpContext?.User ?? new ClaimsPrincipal(new ClaimsIdentity());
    }

    [McpServerTool(Name = "hizmetler", ReadOnly = true)]
    [Description("Klinigin sundugu hizmetleri id, sure (dakika) ve ucret ile listeler. uygun_saatler ve randevu_olustur icin hizmetId buradan alinir.")]
    public async Task<string> Hizmetler()
    {
        var hizmetler = await _db.Hizmetler.AsNoTracking().OrderBy(h => h.Ad).ToListAsync();
        if (hizmetler.Count == 0)
            return "Tanımlı hizmet yok.";
        return string.Join("\n", hizmetler.Select(h => $"- [{h.Id}] {h.Ad}: {h.SureDakika} dk, {h.Ucret:N2} TL"));
    }

    [McpServerTool(Name = "uygun_saatler", ReadOnly = true)]
    [Description("Verilen gun icin, secilen hizmette bos olan hekim ve saatleri listeler.")]
    public async Task<string> UygunSaatler(
        [Description("Hizmet id'si (hizmetler aracindan)")] int hizmetId,
        [Description("Tarih, yyyy-MM-dd bicimde (or. 2026-12-21)")] string tarih)
    {
        if (!DateOnly.TryParse(tarih, out var gun))
            return "Tarih anlaşılamadı. yyyy-MM-dd biçiminde yazın, örneğin 2026-12-21.";
        var hizmet = await _db.Hizmetler.AsNoTracking().FirstOrDefaultAsync(h => h.Id == hizmetId);
        if (hizmet is null)
            return $"{hizmetId} numaralı hizmet bulunamadı. Geçerli id'ler için 'hizmetler' aracını kullanın.";

        var saatler = await _randevuServisi.UygunSaatlerAsync(hizmetId, gun);
        if (saatler.Count == 0)
            return $"{gun:dd.MM.yyyy} ({GunAdlari.Turkce(gun.DayOfWeek)}) günü \"{hizmet.Ad}\" için boş saat yok.";

        var satirlar = saatler
            .GroupBy(s => new { s.VeterinerId, s.VeterinerAdi })
            .Select(g => $"- {g.Key.VeterinerAdi} (veterinerId={g.Key.VeterinerId}): {string.Join(", ", g.Select(s => s.Baslangic.ToString("HH:mm")))}");
        return $"{gun:dd.MM.yyyy} ({GunAdlari.Turkce(gun.DayOfWeek)}) - \"{hizmet.Ad}\" ({hizmet.SureDakika} dk) için boş saatler:\n" + string.Join("\n", satirlar);
    }

    [McpServerTool(Name = "asi_takvimi", ReadOnly = true)]
    [Description("Evcil hayvanin gecmis ve yaklasan asilarini doner. Uye yalnizca kendi hayvanlarini sorgulayabilir.")]
    public async Task<string> AsiTakvimiGetir(
        [Description("Evcil hayvanin adi (or. Pamuk)")] string hayvanAdi)
    {
        var hayvanlar = await _erisim.GorulebilirHayvanlar(_kullanici)
            .AsNoTracking()
            .Include(h => h.AsiKayitlari)
            .Include(h => h.Sahip)
            .Where(h => h.Ad == hayvanAdi.Trim())
            .ToListAsync();

        if (hayvanlar.Count == 0)
            return $"\"{hayvanAdi}\" adında erişebildiğiniz bir evcil hayvan bulunamadı.";

        var parcalar = new List<string>();
        foreach (var hayvan in hayvanlar)
        {
            var takvim = AsiTakvimi.Olustur(hayvan);
            var baslik = hayvanlar.Count > 1 ? $"{hayvan.Ad} ({hayvan.Tur}, sahibi {hayvan.Sahip?.Ad} {hayvan.Sahip?.Soyad})" : $"{hayvan.Ad} ({hayvan.Tur})";
            var yaklasan = takvim.Yaklasan.Count == 0
                ? "  Planlanmış aşı yok."
                : string.Join("\n", takvim.Yaklasan.Select(a => $"  - {a.AsiAdi}: {a.SonrakiDozTarihi:dd.MM.yyyy}" +
                    (a.KalanGun < 0 ? $" ({-a.KalanGun} gün GECİKTİ)" : $" ({a.KalanGun} gün sonra)")));
            var gecmis = takvim.Gecmis.Count == 0
                ? "  Kayıt yok."
                : string.Join("\n", takvim.Gecmis.Select(a => $"  - {a.YapildigiTarih:dd.MM.yyyy}: {a.AsiAdi}"));
            parcalar.Add($"{baslik}\nYaklaşan aşılar:\n{yaklasan}\nGeçmiş aşılar:\n{gecmis}");
        }
        return string.Join("\n\n", parcalar);
    }

    [McpServerTool(Name = "randevu_olustur", Destructive = false, Idempotent = false)]
    [Description("\"Bekliyor\" durumunda randevu olusturur. Hekim musait degilse veya saat cakisiyorsa nedenini aciklar.")]
    public async Task<string> RandevuOlustur(
        [Description("Evcil hayvanin adi (kullanicinin kendi hayvani)")] string hayvanAdi,
        [Description("Hizmet id'si")] int hizmetId,
        [Description("Veteriner id'si (uygun_saatler aracindan)")] int veterinerId,
        [Description("Tarih ve saat, yyyy-MM-dd HH:mm bicimde (or. 2026-12-21 10:30)")] string tarihSaat)
    {
        if (!DateTime.TryParse(tarihSaat, out var baslangic))
            return "Tarih/saat anlaşılamadı. yyyy-MM-dd HH:mm biçiminde yazın, örneğin 2026-12-21 10:30.";

        var hayvanlar = await _erisim.GorulebilirHayvanlar(_kullanici)
            .AsNoTracking()
            .Where(h => h.Ad == hayvanAdi.Trim())
            .Select(h => h.Id)
            .ToListAsync();
        if (hayvanlar.Count == 0)
            return $"Randevu oluşturulamadı: \"{hayvanAdi}\" adında size ait bir evcil hayvan yok.";
        if (hayvanlar.Count > 1)
            return $"Randevu oluşturulamadı: \"{hayvanAdi}\" adında birden fazla hayvan var. Bu işlemi web sitesinden yapın.";

        // Ayni servis: MVC formu ve REST API de bu metodu cagirir (cakisma ve musaitlik kontrolu dahil)
        var sonuc = await _randevuServisi.OlusturAsync(_kullanici, hayvanlar[0], hizmetId, veterinerId, baslangic);
        return sonuc.Basarili
            ? $"{sonuc.Mesaj} Randevu no: {sonuc.Randevu!.Id}."
            : $"Randevu oluşturulamadı: {sonuc.Mesaj}";
    }
}
