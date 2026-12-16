using System.ComponentModel.DataAnnotations;

namespace VeterinerKlinik.Dtos;

// API entity yerine bu DTO'lari dondurur: sadece gereken alanlar disari cikar,
// dongusel iliskiler ve hassas alanlar (KullaniciId, SahipId vb.) gizli kalir.

public record HizmetDto(int Id, string Ad, int SureDakika, decimal Ucret);

public record MusaitlikDto(string Gun, string Baslangic, string Bitis);

public record VeterinerDto(int Id, string AdSoyad, string UzmanlikAlani, List<HizmetDto> Hizmetler, List<MusaitlikDto> CalismaSaatleri);

public record UygunHekimDto(int VeterinerId, string AdSoyad, string UzmanlikAlani, List<string> BosSaatler);

public record AsiDto(int Id, string AsiAdi, DateOnly YapildigiTarih, DateOnly? SonrakiDozTarihi, int? KalanGun);

public record AsiGecmisiDto(int HayvanId, string HayvanAdi, string Tur, List<AsiDto> Gecmis, List<AsiDto> Yaklasan);

public record HizmetRaporDto(int HizmetId, string HizmetAdi, int RandevuSayisi, int TamamlananSayisi, decimal Ciro);

public record CiroRaporuDto(DateOnly? Baslangic, DateOnly? Bitis, int ToplamRandevu, decimal ToplamCiro, List<HizmetRaporDto> Hizmetler);

public record RandevuDto(int Id, string HayvanAdi, string HizmetAdi, string Veteriner, DateTime Baslangic, DateTime Bitis, decimal Ucret, string Durum);

public record HataDto(string Mesaj);

public class RandevuOlusturDto
{
    [Required] public int? EvcilHayvanId { get; set; }
    [Required] public int? HizmetId { get; set; }
    [Required] public int? VeterinerId { get; set; }
    [Required] public DateTime? Baslangic { get; set; }
}
