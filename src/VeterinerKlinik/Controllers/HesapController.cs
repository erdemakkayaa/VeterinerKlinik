using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VeterinerKlinik.Models;
using VeterinerKlinik.ViewModels;

namespace VeterinerKlinik.Controllers;

// Turkce giris, uye olma ve cikis sayfalari. Uye olan herkes "Uye" rolunu alir.
public class HesapController : Controller
{
    private readonly SignInManager<Kullanici> _girisYoneticisi;
    private readonly UserManager<Kullanici> _kullaniciYoneticisi;

    public HesapController(SignInManager<Kullanici> girisYoneticisi, UserManager<Kullanici> kullaniciYoneticisi)
    {
        _girisYoneticisi = girisYoneticisi;
        _kullaniciYoneticisi = kullaniciYoneticisi;
    }

    [AllowAnonymous]
    public IActionResult Giris(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View(new GirisModel());
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Giris(GirisModel model, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        if (!ModelState.IsValid)
            return View(model);

        var sonuc = await _girisYoneticisi.PasswordSignInAsync(model.Eposta, model.Sifre, model.BeniHatirla, lockoutOnFailure: false);
        if (!sonuc.Succeeded)
        {
            ModelState.AddModelError(string.Empty, "E-posta veya şifre hatalı.");
            return View(model);
        }

        // Acik yonlendirme saldirisina karsi yalnizca site ici adreslere don
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);
        return RedirectToAction("Index", "Home");
    }

    [AllowAnonymous]
    public IActionResult Kayit() => View(new KayitModel());

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Kayit(KayitModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var kullanici = new Kullanici
        {
            UserName = model.Eposta,
            Email = model.Eposta,
            Ad = model.Ad,
            Soyad = model.Soyad
        };
        var sonuc = await _kullaniciYoneticisi.CreateAsync(kullanici, model.Sifre);
        if (!sonuc.Succeeded)
        {
            foreach (var hata in sonuc.Errors)
                ModelState.AddModelError(string.Empty, hata.Code == "DuplicateUserName" || hata.Code == "DuplicateEmail"
                    ? "Bu e-posta ile kayıtlı bir hesap var."
                    : hata.Description);
            return View(model);
        }

        await _kullaniciYoneticisi.AddToRoleAsync(kullanici, Roller.Uye);
        await _girisYoneticisi.SignInAsync(kullanici, isPersistent: false);
        TempData["Mesaj"] = "Hoş geldiniz! Şimdi evcil hayvanınızı ekleyebilirsiniz.";
        return RedirectToAction("Index", "EvcilHayvanlar");
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cikis()
    {
        await _girisYoneticisi.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [AllowAnonymous]
    public IActionResult ErisimEngellendi() => View();
}
