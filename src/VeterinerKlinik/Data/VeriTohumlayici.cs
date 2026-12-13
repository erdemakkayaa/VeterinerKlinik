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
    }
}
