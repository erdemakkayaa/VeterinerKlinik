namespace VeterinerKlinik.Models;

// Rol adlari tek yerde tutulur; [Authorize(Roles = Roller.Admin)] gibi kullanilir.
public static class Roller
{
    public const string Admin = "Admin";
    public const string Veteriner = "Veteriner";
    public const string Uye = "Uye";
}
