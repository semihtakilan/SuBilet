using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SuBilet.Models;
using SuBilet.Models.ViewModels;

namespace SuBilet.Controllers;

// Kayıt, giriş ve çıkış işlemleri (ASP.NET Core Identity)
public class HesapController : Controller
{
    private readonly UserManager<Kullanici> _kullaniciYoneticisi;
    private readonly SignInManager<Kullanici> _girisYoneticisi;
    private readonly ILogger<HesapController> _gunluk;

    public HesapController(UserManager<Kullanici> kullaniciYoneticisi, SignInManager<Kullanici> girisYoneticisi,
        ILogger<HesapController> gunluk)
    {
        _kullaniciYoneticisi = kullaniciYoneticisi;
        _girisYoneticisi = girisYoneticisi;
        _gunluk = gunluk;
    }

    [HttpGet]
    public IActionResult Kayit()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Home");
        }
        return View(new KayitViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Kayit(KayitViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var kullanici = new Kullanici
        {
            UserName = model.Eposta.Trim(),
            Email = model.Eposta.Trim(),
            PhoneNumber = model.Telefon.Trim(),
            Ad = model.Ad.Trim(),
            Soyad = model.Soyad.Trim()
        };

        var sonuc = await _kullaniciYoneticisi.CreateAsync(kullanici, model.Sifre);
        if (!sonuc.Succeeded)
        {
            // Identity hataları (aynı e-posta, zayıf şifre...) formun üstünde gösterilir
            foreach (var hata in sonuc.Errors)
            {
                ModelState.AddModelError("", hata.Description);
            }
            return View(model);
        }

        // Kendi kendine kayıt olan herkes yolcudur
        await _kullaniciYoneticisi.AddToRoleAsync(kullanici, Roller.Yolcu);
        await _girisYoneticisi.SignInAsync(kullanici, isPersistent: false);
        _gunluk.LogInformation("Yeni yolcu kaydı (web): {Eposta}, kullanıcı {KullaniciId}", kullanici.Email, kullanici.Id);

        TempData["Mesaj"] = $"Hoş geldin {kullanici.Ad}! Hesabın oluşturuldu.";
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult Giris(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View(new GirisViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Giris(GirisViewModel model, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        // 5 hatalı denemede hesap 5 dakika kilitlenir (Program.cs)
        var sonuc = await _girisYoneticisi.PasswordSignInAsync(
            model.Eposta.Trim(), model.Sifre, model.BeniHatirla, lockoutOnFailure: true);

        if (sonuc.Succeeded)
        {
            _gunluk.LogInformation("Giriş yapıldı (web): {Eposta}", model.Eposta.Trim());

            // Sadece kendi sitemizdeki adreslere dön (açık yönlendirme saldırısına karşı)
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return LocalRedirect(returnUrl);
            }
            return RedirectToAction("Index", "Home");
        }

        if (sonuc.IsLockedOut)
        {
            _gunluk.LogWarning("Kilitli hesaba giriş denemesi (web): {Eposta}", model.Eposta.Trim());
            ModelState.AddModelError("", "Çok fazla hatalı deneme yapıldı. Birkaç dakika sonra tekrar deneyin.");
        }
        else
        {
            _gunluk.LogWarning("Hatalı giriş denemesi (web): {Eposta}", model.Eposta.Trim());
            ModelState.AddModelError("", "E-posta veya şifre hatalı.");
        }
        return View(model);
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cikis()
    {
        await _girisYoneticisi.SignOutAsync();
        TempData["Mesaj"] = "Çıkış yapıldı.";
        return RedirectToAction("Index", "Home");
    }

    public IActionResult ErisimEngellendi()
    {
        return View();
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Profil()
    {
        var kullanici = await _kullaniciYoneticisi.GetUserAsync(User);
        if (kullanici == null)
        {
            return RedirectToAction(nameof(Giris));
        }

        var model = new ProfilViewModel
        {
            Bilgi = new ProfilBilgiFormu
            {
                Ad = kullanici.Ad,
                Soyad = kullanici.Soyad,
                Eposta = kullanici.Email ?? "",
                Telefon = kullanici.PhoneNumber ?? ""
            }
        };
        return View(model);
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ProfilGuncelle([Bind(Prefix = "Bilgi")] ProfilBilgiFormu form)
    {
        var kullanici = await _kullaniciYoneticisi.GetUserAsync(User);
        if (kullanici == null)
        {
            return RedirectToAction(nameof(Giris));
        }

        if (!ModelState.IsValid)
        {
            return View("Profil", new ProfilViewModel { Bilgi = form });
        }

        var yeniEposta = form.Eposta.Trim();
        var yeniTelefon = form.Telefon.Trim();

        // E-posta değiştiyse başka kullanıcıda olup olmadığını kontrol et
        if (!string.Equals(kullanici.Email, yeniEposta, StringComparison.OrdinalIgnoreCase))
        {
            var epostaSonuc = await _kullaniciYoneticisi.SetEmailAsync(kullanici, yeniEposta);
            if (!epostaSonuc.Succeeded)
            {
                foreach (var hata in epostaSonuc.Errors)
                    ModelState.AddModelError("Bilgi.Eposta", hata.Description);
                return View("Profil", new ProfilViewModel { Bilgi = form });
            }
            await _kullaniciYoneticisi.SetUserNameAsync(kullanici, yeniEposta);
        }

        if (kullanici.PhoneNumber != yeniTelefon)
        {
            var telSonuc = await _kullaniciYoneticisi.SetPhoneNumberAsync(kullanici, yeniTelefon);
            if (!telSonuc.Succeeded)
            {
                foreach (var hata in telSonuc.Errors)
                    ModelState.AddModelError("Bilgi.Telefon", hata.Description);
                return View("Profil", new ProfilViewModel { Bilgi = form });
            }
        }

        kullanici.Ad = form.Ad.Trim();
        kullanici.Soyad = form.Soyad.Trim();

        var guncelleSonuc = await _kullaniciYoneticisi.UpdateAsync(kullanici);
        if (!guncelleSonuc.Succeeded)
        {
            foreach (var hata in guncelleSonuc.Errors)
                ModelState.AddModelError("", hata.Description);
            return View("Profil", new ProfilViewModel { Bilgi = form });
        }

        // Üst menüdeki AdSoyad claim'inin anında yenilenmesi için oturum çerezini tazele
        await _girisYoneticisi.RefreshSignInAsync(kullanici);

        TempData["Mesaj"] = "Profil bilgileriniz güncellendi.";
        return RedirectToAction(nameof(Profil));
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SifreDegistir([Bind(Prefix = "Sifre")] SifreDegistirFormu form)
    {
        var kullanici = await _kullaniciYoneticisi.GetUserAsync(User);
        if (kullanici == null)
        {
            return RedirectToAction(nameof(Giris));
        }

        var bilgiFormu = new ProfilBilgiFormu
        {
            Ad = kullanici.Ad,
            Soyad = kullanici.Soyad,
            Eposta = kullanici.Email ?? "",
            Telefon = kullanici.PhoneNumber ?? ""
        };

        if (!ModelState.IsValid)
        {
            return View("Profil", new ProfilViewModel { Bilgi = bilgiFormu, Sifre = form });
        }

        var sonuc = await _kullaniciYoneticisi.ChangePasswordAsync(kullanici, form.MevcutSifre, form.YeniSifre);
        if (!sonuc.Succeeded)
        {
            foreach (var hata in sonuc.Errors)
            {
                ModelState.AddModelError("", hata.Description);
            }
            return View("Profil", new ProfilViewModel { Bilgi = bilgiFormu, Sifre = form });
        }

        await _girisYoneticisi.RefreshSignInAsync(kullanici);
        TempData["Mesaj"] = "Şifreniz başarıyla değiştirildi.";
        return RedirectToAction(nameof(Profil));
    }
}
