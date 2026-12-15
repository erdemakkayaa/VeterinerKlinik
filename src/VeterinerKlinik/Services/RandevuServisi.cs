using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Data;
using VeterinerKlinik.Models;

namespace VeterinerKlinik.Services;

public record IslemSonucu(bool Basarili, string Mesaj, Randevu? Randevu = null)
{
    public static IslemSonucu Hata(string mesaj) => new(false, mesaj);
}

public record UygunSaat(int VeterinerId, string VeterinerAdi, DateTime Baslangic, DateTime Bitis);

// Randevu is kurallari tek yerde: MVC, REST API ve MCP sunucusu ayni metotlari cagirir.
public class RandevuServisi
{
    // Uygun saatler bu araliklarla listelenir
    public const int SaatAdimiDakika = 15;

    // Bu durumdaki randevular hekimin takviminde yer kaplar
    private static readonly RandevuDurumu[] AktifDurumlar =
        { RandevuDurumu.Bekliyor, RandevuDurumu.Onaylandi, RandevuDurumu.Tamamlandi };

    private readonly UygulamaDbContext _db;
    private readonly ErisimServisi _erisim;

    public RandevuServisi(UygulamaDbContext db, ErisimServisi erisim)
    {
        _db = db;
        _erisim = erisim;
    }

    // Kullanicinin gorebilecegi randevular: Admin hepsi, Veteriner kendi randevulari, Uye kendi hayvanlarininki
    public IQueryable<Randevu> GorulebilirRandevular(ClaimsPrincipal kullanici)
    {
        var sorgu = _db.Randevular.AsQueryable();
        if (kullanici.IsInRole(Roller.Admin))
            return sorgu;

        var id = ErisimServisi.KullaniciId(kullanici);
        if (kullanici.IsInRole(Roller.Veteriner))
            return sorgu.Where(r => r.Veteriner!.KullaniciId == id);

        return sorgu.Where(r => r.EvcilHayvan!.SahipId == id);
    }

    // Secilen gun ve hizmet icin bos saatleri getirir (veterinerId verilmezse hizmeti veren tum hekimler)
    public async Task<List<UygunSaat>> UygunSaatlerAsync(int hizmetId, DateOnly tarih, int? veterinerId = null)
    {
        var hizmet = await _db.Hizmetler.AsNoTracking().FirstOrDefaultAsync(h => h.Id == hizmetId);
        if (hizmet is null)
            return new();

        var gun = tarih.DayOfWeek;
        var veterinerler = await _db.Veterinerler
            .AsNoTracking()
            .Where(v => v.Hizmetler.Any(h => h.Id == hizmetId))
            .Where(v => veterinerId == null || v.Id == veterinerId)
            .Select(v => new
            {
                v.Id,
                AdSoyad = v.Ad + " " + v.Soyad,
                Araliklar = v.MusaitlikSaatleri.Where(m => m.Gun == gun).ToList()
            })
            .ToListAsync();

        var gunBasi = tarih.ToDateTime(TimeOnly.MinValue);
        var gunSonu = gunBasi.AddDays(1);
        var idler = veterinerler.Select(v => v.Id).ToList();
        var doluRandevular = await _db.Randevular
            .AsNoTracking()
            .Where(r => idler.Contains(r.VeterinerId) && AktifDurumlar.Contains(r.Durum))
            .Where(r => r.BaslangicZamani < gunSonu && r.BaslangicZamani >= gunBasi.AddHours(-12))
            .Select(r => new { r.VeterinerId, r.BaslangicZamani, r.SureDakika })
            .ToListAsync();

        var simdi = DateTime.Now;
        var sonuc = new List<UygunSaat>();
        foreach (var v in veterinerler)
        {
            foreach (var aralik in v.Araliklar.OrderBy(a => a.BaslangicSaati))
            {
                var baslangic = tarih.ToDateTime(aralik.BaslangicSaati);
                var bitisSiniri = tarih.ToDateTime(aralik.BitisSaati);
                for (var t = baslangic; t.AddMinutes(hizmet.SureDakika) <= bitisSiniri; t = t.AddMinutes(SaatAdimiDakika))
                {
                    var bitis = t.AddMinutes(hizmet.SureDakika);
                    if (t <= simdi)
                        continue;
                    var cakisiyor = doluRandevular.Any(r => r.VeterinerId == v.Id &&
                        r.BaslangicZamani < bitis && t < r.BaslangicZamani.AddMinutes(r.SureDakika));
                    if (!cakisiyor)
                        sonuc.Add(new UygunSaat(v.Id, v.AdSoyad, t, bitis));
                }
            }
        }
        return sonuc.OrderBy(s => s.Baslangic).ThenBy(s => s.VeterinerAdi).ToList();
    }

    // Randevu olusturur. Tum kurallar burada kontrol edilir; hata varsa nedeni aciklanir.
    public async Task<IslemSonucu> OlusturAsync(ClaimsPrincipal kullanici, int hayvanId, int hizmetId, int veterinerId, DateTime baslangic)
    {
        var hayvan = await _erisim.GorulebilirHayvanlar(kullanici).AsNoTracking().FirstOrDefaultAsync(h => h.Id == hayvanId);
        if (hayvan is null)
            return IslemSonucu.Hata("Evcil hayvan bulunamadı veya size ait değil.");
        if (kullanici.IsInRole(Roller.Veteriner) && !kullanici.IsInRole(Roller.Admin))
            return IslemSonucu.Hata("Veterinerler randevu oluşturamaz; randevuyu hayvan sahibi veya Admin oluşturur.");

        var hizmet = await _db.Hizmetler.AsNoTracking().FirstOrDefaultAsync(h => h.Id == hizmetId);
        if (hizmet is null)
            return IslemSonucu.Hata("Hizmet bulunamadı.");

        var veteriner = await _db.Veterinerler
            .AsNoTracking()
            .Include(v => v.Hizmetler)
            .Include(v => v.MusaitlikSaatleri)
            .FirstOrDefaultAsync(v => v.Id == veterinerId);
        if (veteriner is null)
            return IslemSonucu.Hata("Veteriner bulunamadı.");
        if (veteriner.Hizmetler.All(h => h.Id != hizmetId))
            return IslemSonucu.Hata($"{veteriner.AdSoyad} \"{hizmet.Ad}\" hizmetini vermiyor.");

        if (baslangic <= DateTime.Now)
            return IslemSonucu.Hata("Geçmiş bir saate randevu alınamaz.");

        var bitis = baslangic.AddMinutes(hizmet.SureDakika);
        var basSaat = TimeOnly.FromDateTime(baslangic);
        var bitSaat = TimeOnly.FromDateTime(bitis);
        var musait = bitis.Date == baslangic.Date && veteriner.MusaitlikSaatleri.Any(m =>
            m.Gun == baslangic.DayOfWeek && m.BaslangicSaati <= basSaat && bitSaat <= m.BitisSaati);
        if (!musait)
        {
            var gunluk = veteriner.MusaitlikSaatleri.Where(m => m.Gun == baslangic.DayOfWeek)
                .OrderBy(m => m.BaslangicSaati)
                .Select(m => $"{m.BaslangicSaati:HH\\:mm}-{m.BitisSaati:HH\\:mm}").ToList();
            var aciklama = gunluk.Count == 0 ? "o gün çalışmıyor" : "o gün yalnızca " + string.Join(", ", gunluk) + " saatlerinde çalışıyor";
            return IslemSonucu.Hata($"{veteriner.AdSoyad} {aciklama}. \"{hizmet.Ad}\" {hizmet.SureDakika} dakika sürüyor ve bu aralığa sığmalı.");
        }

        // Hekimin cakisan randevusu (hizmet suresi hesaba katilir)
        var hekimCakisma = await _db.Randevular
            .AsNoTracking()
            .Include(r => r.Hizmet)
            .Where(r => r.VeterinerId == veterinerId && AktifDurumlar.Contains(r.Durum))
            .Where(r => r.BaslangicZamani < bitis && baslangic < r.BaslangicZamani.AddMinutes(r.SureDakika))
            .FirstOrDefaultAsync();
        if (hekimCakisma is not null)
            return IslemSonucu.Hata($"{veteriner.AdSoyad} {hekimCakisma.BaslangicZamani:HH\\:mm}-{hekimCakisma.BitisZamani:HH\\:mm} arasında başka bir randevuda. Lütfen başka bir saat seçin.");

        // Ayni hayvanin ayni saatte baska randevusu
        var hayvanCakisma = await _db.Randevular
            .AsNoTracking()
            .AnyAsync(r => r.EvcilHayvanId == hayvanId && AktifDurumlar.Contains(r.Durum) &&
                           r.BaslangicZamani < bitis && baslangic < r.BaslangicZamani.AddMinutes(r.SureDakika));
        if (hayvanCakisma)
            return IslemSonucu.Hata($"{hayvan.Ad} için bu saatlerde zaten bir randevu var.");

        var randevu = new Randevu
        {
            EvcilHayvanId = hayvanId,
            HizmetId = hizmetId,
            VeterinerId = veterinerId,
            BaslangicZamani = baslangic,
            SureDakika = hizmet.SureDakika,
            Ucret = hizmet.Ucret,
            Durum = RandevuDurumu.Bekliyor,
            OlusturmaZamani = DateTime.Now
        };
        _db.Randevular.Add(randevu);
        await _db.SaveChangesAsync();
        return new IslemSonucu(true, $"{hayvan.Ad} için {baslangic:dd.MM.yyyy HH:mm} randevusu oluşturuldu. Onay bekleniyor.", randevu);
    }

    // Onay/red/tamamlama: Admin her randevuyu, Veteriner yalnizca kendi randevusunu yonetir.
    // Uye kendi randevusunu iptal edebilir.
    public async Task<IslemSonucu> DurumDegistirAsync(ClaimsPrincipal kullanici, int randevuId, RandevuDurumu yeniDurum, string? muayeneNotu = null)
    {
        var randevu = await GorulebilirRandevular(kullanici).FirstOrDefaultAsync(r => r.Id == randevuId);
        if (randevu is null)
            return IslemSonucu.Hata("Randevu bulunamadı.");

        var personel = ErisimServisi.PersonelMi(kullanici);
        var gecerli = (randevu.Durum, yeniDurum) switch
        {
            (RandevuDurumu.Bekliyor, RandevuDurumu.Onaylandi) => personel,
            (RandevuDurumu.Bekliyor, RandevuDurumu.Reddedildi) => personel,
            (RandevuDurumu.Onaylandi, RandevuDurumu.Tamamlandi) => personel,
            (RandevuDurumu.Bekliyor, RandevuDurumu.IptalEdildi) => true,
            (RandevuDurumu.Onaylandi, RandevuDurumu.IptalEdildi) => true,
            _ => false
        };
        if (!gecerli)
            return IslemSonucu.Hata($"\"{DurumAdi(randevu.Durum)}\" durumundaki randevu \"{DurumAdi(yeniDurum)}\" yapılamaz.");

        if (yeniDurum == RandevuDurumu.Tamamlandi)
        {
            if (string.IsNullOrWhiteSpace(muayeneNotu))
                return IslemSonucu.Hata("Randevuyu tamamlamak için muayene notu girin.");
            randevu.MuayeneNotu = muayeneNotu.Trim();
        }

        randevu.Durum = yeniDurum;
        await _db.SaveChangesAsync();
        return new IslemSonucu(true, $"Randevu durumu: {DurumAdi(yeniDurum)}.", randevu);
    }

    public static string DurumAdi(RandevuDurumu durum) => durum switch
    {
        RandevuDurumu.Bekliyor => "Bekliyor",
        RandevuDurumu.Onaylandi => "Onaylandı",
        RandevuDurumu.Reddedildi => "Reddedildi",
        RandevuDurumu.Tamamlandi => "Tamamlandı",
        _ => "İptal Edildi"
    };
}
