using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Models;

namespace VeterinerKlinik.Data;

// Uygulama acilirken bekleyen migration'lari uygular, rolleri ve admin hesabini olusturur.
public static class VeriTohumlayici
{
    // Odev metnindeki zorunlu admin hesabi (ogrencinumarasi@sakarya.edu.tr / sau)
    private const string AdminEposta = "b241210382@sakarya.edu.tr";
    private const string AdminSifre = "sau";

    public static async Task TohumlaAsync(IServiceProvider servisler)
    {
        using var kapsam = servisler.CreateScope();
        var db = kapsam.ServiceProvider.GetRequiredService<UygulamaDbContext>();
        var rolYoneticisi = kapsam.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var kullaniciYoneticisi = kapsam.ServiceProvider.GetRequiredService<UserManager<Kullanici>>();

        // SQL Server: migration'lar uygulanir. SQLite (Mac/Linux): migration'lar SQL Server'a ozel
        // oldugu icin tablolar modelden dogrudan olusturulur.
        if (db.Database.IsSqlite())
            await db.Database.EnsureCreatedAsync();
        else
            await db.Database.MigrateAsync();

        foreach (var rol in new[] { Roller.Admin, Roller.Veteriner, Roller.Uye })
        {
            if (!await rolYoneticisi.RoleExistsAsync(rol))
                await rolYoneticisi.CreateAsync(new IdentityRole(rol));
        }

        var admin = await kullaniciYoneticisi.FindByEmailAsync(AdminEposta);
        if (admin is null)
        {
            admin = new Kullanici
            {
                UserName = AdminEposta,
                Email = AdminEposta,
                EmailConfirmed = true,
                Ad = "Sistem",
                Soyad = "Yöneticisi"
            };
            var sonuc = await kullaniciYoneticisi.CreateAsync(admin, AdminSifre);
            if (!sonuc.Succeeded)
                throw new InvalidOperationException("Admin oluşturulamadı: " +
                    string.Join(", ", sonuc.Errors.Select(e => e.Description)));
        }

        if (!await kullaniciYoneticisi.IsInRoleAsync(admin, Roller.Admin))
            await kullaniciYoneticisi.AddToRoleAsync(admin, Roller.Admin);

        await OrnekVerileriEkleAsync(db, kullaniciYoneticisi);
    }

    // Veritabani bossa denemek ve sunum yapmak icin ornek veriler eklenir (bir kez).
    // Ornek hesaplar: veteriner1@klinik.com / vet123, uye@ornek.com / uye123
    private static async Task OrnekVerileriEkleAsync(UygulamaDbContext db, UserManager<Kullanici> kullaniciYoneticisi)
    {
        if (await db.Hizmetler.AnyAsync())
            return;

        var muayene = new Hizmet { Ad = "Genel Muayene", SureDakika = 30, Ucret = 600, Aciklama = "Genel sağlık kontrolü" };
        var asi = new Hizmet { Ad = "Aşı Uygulaması", SureDakika = 15, Ucret = 450, Aciklama = "Karma, kuduz ve diğer aşılar" };
        var kisirlastirma = new Hizmet { Ad = "Kısırlaştırma", SureDakika = 120, Ucret = 4500, Aciklama = "Ameliyat ve kısa gözlem" };
        var dis = new Hizmet { Ad = "Diş Temizliği", SureDakika = 60, Ucret = 1800 };
        var bakim = new Hizmet { Ad = "Tıraş ve Bakım", SureDakika = 45, Ucret = 900 };
        db.Hizmetler.AddRange(muayene, asi, kisirlastirma, dis, bakim);

        var vet1 = await VeterinerOlustur(kullaniciYoneticisi, "veteriner1@klinik.com", "Ayşe", "Yılmaz", "Küçük Hayvan",
            new[] { muayene, asi, dis });
        var vet2 = await VeterinerOlustur(kullaniciYoneticisi, "veteriner2@klinik.com", "Mehmet", "Demir", "Cerrahi",
            new[] { muayene, kisirlastirma });
        var vet3 = await VeterinerOlustur(kullaniciYoneticisi, "veteriner3@klinik.com", "Zeynep", "Kaya", "Dermatoloji",
            new[] { muayene, bakim, asi });
        db.Veterinerler.AddRange(vet1, vet2, vet3);

        // Hafta ici 09:00-17:00, cumartesi 10:00-14:00 (Mehmet Bey cumartesi calismaz)
        foreach (var v in new[] { vet1, vet2, vet3 })
        {
            foreach (var gun in new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday })
                v.MusaitlikSaatleri.Add(new MusaitlikSaati { Gun = gun, BaslangicSaati = new(9, 0), BitisSaati = new(17, 0) });
            if (v != vet2)
                v.MusaitlikSaatleri.Add(new MusaitlikSaati { Gun = DayOfWeek.Saturday, BaslangicSaati = new(10, 0), BitisSaati = new(14, 0) });
        }

        var uye = new Kullanici { UserName = "uye@ornek.com", Email = "uye@ornek.com", EmailConfirmed = true, Ad = "Elif", Soyad = "Arslan" };
        await kullaniciYoneticisi.CreateAsync(uye, "uye123");
        await kullaniciYoneticisi.AddToRoleAsync(uye, Roller.Uye);

        var bugun = DateOnly.FromDateTime(DateTime.Today);
        var pamuk = new EvcilHayvan { Ad = "Pamuk", Tur = "Kedi", Irk = "Van Kedisi", DogumTarihi = bugun.AddYears(-3).AddMonths(-2), Kilo = 4.20m, SahipId = uye.Id };
        var karabas = new EvcilHayvan { Ad = "Karabaş", Tur = "Köpek", Irk = "Kangal", DogumTarihi = bugun.AddYears(-5), Kilo = 48.50m, SahipId = uye.Id };
        db.EvcilHayvanlar.AddRange(pamuk, karabas);

        pamuk.AsiKayitlari.Add(new AsiKaydi { AsiAdi = "Kedi Karma (FVRCP)", YapildigiTarih = bugun.AddMonths(-11), SonrakiDozTarihi = bugun.AddDays(20) });
        pamuk.AsiKayitlari.Add(new AsiKaydi { AsiAdi = "Kuduz", YapildigiTarih = bugun.AddMonths(-6), SonrakiDozTarihi = bugun.AddMonths(6) });
        pamuk.AsiKayitlari.Add(new AsiKaydi { AsiAdi = "İç Parazit", YapildigiTarih = bugun.AddMonths(-4), SonrakiDozTarihi = bugun.AddDays(-5) });
        karabas.AsiKayitlari.Add(new AsiKaydi { AsiAdi = "Karma (DHPPi)", YapildigiTarih = bugun.AddMonths(-2), SonrakiDozTarihi = bugun.AddMonths(10) });
        karabas.AsiKayitlari.Add(new AsiKaydi { AsiAdi = "Kuduz", YapildigiTarih = bugun.AddMonths(-2), SonrakiDozTarihi = bugun.AddMonths(10) });

        // Gecmiste tamamlanmis ve ileride bekleyen randevular (en yakin hafta ici gunler)
        var gecen = EnYakinHaftaIci(DateTime.Today.AddDays(-14));
        var sonraki = EnYakinHaftaIci(DateTime.Today.AddDays(3));
        db.Randevular.AddRange(
            YeniRandevu(pamuk, muayene, vet1, gecen.AddHours(10), RandevuDurumu.Tamamlandi, "Genel durumu iyi. Tüy dökülmesi mevsimsel."),
            YeniRandevu(karabas, asi, vet3, gecen.AddHours(11), RandevuDurumu.Tamamlandi, "Karma ve kuduz aşıları yapıldı."),
            YeniRandevu(karabas, muayene, vet2, gecen.AddDays(1).AddHours(14), RandevuDurumu.Reddedildi, null),
            YeniRandevu(pamuk, dis, vet1, sonraki.AddHours(10), RandevuDurumu.Onaylandi, null),
            YeniRandevu(karabas, muayene, vet2, sonraki.AddHours(13), RandevuDurumu.Bekliyor, null));

        await db.SaveChangesAsync();
    }

    private static async Task<Veteriner> VeterinerOlustur(UserManager<Kullanici> yonetici, string eposta, string ad, string soyad,
        string uzmanlik, IEnumerable<Hizmet> hizmetler)
    {
        var kullanici = new Kullanici { UserName = eposta, Email = eposta, EmailConfirmed = true, Ad = ad, Soyad = soyad };
        await yonetici.CreateAsync(kullanici, "vet123");
        await yonetici.AddToRoleAsync(kullanici, Roller.Veteriner);
        return new Veteriner { Ad = ad, Soyad = soyad, UzmanlikAlani = uzmanlik, KullaniciId = kullanici.Id, Hizmetler = hizmetler.ToList() };
    }

    private static Randevu YeniRandevu(EvcilHayvan hayvan, Hizmet hizmet, Veteriner veteriner, DateTime baslangic,
        RandevuDurumu durum, string? not) => new()
    {
        EvcilHayvan = hayvan,
        Hizmet = hizmet,
        Veteriner = veteriner,
        BaslangicZamani = baslangic,
        SureDakika = hizmet.SureDakika,
        Ucret = hizmet.Ucret,
        Durum = durum,
        MuayeneNotu = not,
        OlusturmaZamani = baslangic.AddDays(-3)
    };

    private static DateTime EnYakinHaftaIci(DateTime tarih)
    {
        while (tarih.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            tarih = tarih.AddDays(1);
        return tarih.Date;
    }
}
