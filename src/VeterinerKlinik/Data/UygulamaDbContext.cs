using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Models;

namespace VeterinerKlinik.Data;

// Veritabani ile uygulama arasindaki kopru. Her DbSet bir tabloya karsilik gelir.
// IdentityDbContext kullanici, rol ve giris tablolarini (AspNetUsers, AspNetRoles...) da ekler.
public class UygulamaDbContext : IdentityDbContext<Kullanici>
{
    public UygulamaDbContext(DbContextOptions<UygulamaDbContext> options) : base(options)
    {
    }

    public DbSet<Hizmet> Hizmetler => Set<Hizmet>();
    public DbSet<Veteriner> Veterinerler => Set<Veteriner>();
    public DbSet<MusaitlikSaati> MusaitlikSaatleri => Set<MusaitlikSaati>();
    public DbSet<EvcilHayvan> EvcilHayvanlar => Set<EvcilHayvan>();
    public DbSet<AsiKaydi> AsiKayitlari => Set<AsiKaydi>();
    public DbSet<Randevu> Randevular => Set<Randevu>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Veteriner <-> Hizmet coka cok: ara tablo "VeterinerHizmet"
        modelBuilder.Entity<Veteriner>()
            .HasMany(v => v.Hizmetler)
            .WithMany(h => h.Veterinerler)
            .UsingEntity(j => j.ToTable("VeterinerHizmet"));

        // Veteriner silinince musaitlik saatleri de silinir
        modelBuilder.Entity<MusaitlikSaati>()
            .HasOne(m => m.Veteriner)
            .WithMany(v => v.MusaitlikSaatleri)
            .HasForeignKey(m => m.VeterinerId)
            .OnDelete(DeleteBehavior.Cascade);

        // Hayvan silinince asi kayitlari da silinir
        modelBuilder.Entity<AsiKaydi>()
            .HasOne(a => a.EvcilHayvan)
            .WithMany(h => h.AsiKayitlari)
            .HasForeignKey(a => a.EvcilHayvanId)
            .OnDelete(DeleteBehavior.Cascade);

        // Randevusu olan hayvan, hizmet veya veteriner silinemez (gecmis kayitlar korunur)
        modelBuilder.Entity<Randevu>(r =>
        {
            r.HasOne(x => x.EvcilHayvan).WithMany(h => h.Randevular)
                .HasForeignKey(x => x.EvcilHayvanId).OnDelete(DeleteBehavior.Restrict);
            r.HasOne(x => x.Hizmet).WithMany(h => h.Randevular)
                .HasForeignKey(x => x.HizmetId).OnDelete(DeleteBehavior.Restrict);
            r.HasOne(x => x.Veteriner).WithMany(v => v.Randevular)
                .HasForeignKey(x => x.VeterinerId).OnDelete(DeleteBehavior.Restrict);

            // Cakisma kontrolu bu iki alana gore sorgu yapacak
            r.HasIndex(x => new { x.VeterinerId, x.BaslangicZamani });
            r.Property(x => x.Durum).HasConversion<string>().HasMaxLength(20);
        });

        // Uye silinince hayvanlari da silinir
        modelBuilder.Entity<EvcilHayvan>()
            .HasOne(h => h.Sahip)
            .WithMany(k => k.EvcilHayvanlar)
            .HasForeignKey(h => h.SahipId)
            .OnDelete(DeleteBehavior.Cascade);

        // Veterinerin kullanici hesabi silinirse veteriner kaydi kalir, baglanti kopar
        modelBuilder.Entity<Veteriner>()
            .HasOne(v => v.Kullanici)
            .WithMany()
            .HasForeignKey(v => v.KullaniciId)
            .OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<Veteriner>().HasIndex(v => v.KullaniciId).IsUnique().HasFilter("[KullaniciId] IS NOT NULL");
    }
}
