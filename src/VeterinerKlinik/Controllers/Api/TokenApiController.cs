using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VeterinerKlinik.Dtos;
using VeterinerKlinik.Models;

namespace VeterinerKlinik.Controllers.Api;

// MCP istemcisi (or. MCP Inspector, Claude Desktop) cerez kullanamaz.
// Bu uc nokta e-posta/sifre ile kisa omurlu bir "Bearer" erisim anahtari verir;
// istemci bunu "Authorization: Bearer <anahtar>" basligiyla /mcp adresine gonderir.
[ApiController]
[Route("api/token")]
public class TokenApiController : ControllerBase
{
    private readonly SignInManager<Kullanici> _girisYoneticisi;

    public TokenApiController(SignInManager<Kullanici> girisYoneticisi)
    {
        _girisYoneticisi = girisYoneticisi;
    }

    public record TokenIstegi(string Eposta, string Sifre);

    // POST api/token  { "eposta": "...", "sifre": "..." }  -> 200 { accessToken, expiresIn, ... } veya 401
    [HttpPost]
    public async Task<IActionResult> Al(TokenIstegi istek)
    {
        _girisYoneticisi.AuthenticationScheme = IdentityConstants.BearerScheme;
        var sonuc = await _girisYoneticisi.PasswordSignInAsync(istek.Eposta, istek.Sifre, isPersistent: false, lockoutOnFailure: false);
        if (!sonuc.Succeeded)
            return Unauthorized(new HataDto("E-posta veya şifre hatalı."));

        // Yanit govdesini (accessToken) Bearer dogrulama isleyicisi yazar
        return new EmptyResult();
    }
}
