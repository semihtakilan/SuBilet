using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SuBilet.Data;
using SuBilet.Models;
using SuBilet.Models.ViewModels;

namespace SuBilet.Areas.Admin.Controllers;

public class KullanicilarController : AdminControllerBase
{
    private readonly UserManager<Kullanici> _userManager;
    private readonly AppDbContext _context;
    private readonly ILogger<KullanicilarController> _gunluk;

    public KullanicilarController(UserManager<Kullanici> userManager, AppDbContext context,
        ILogger<KullanicilarController> gunluk)
    {
        _userManager = userManager;
        _context = context;
        _gunluk = gunluk;
    }

    // GET: Admin/Kullanicilar
    public async Task<IActionResult> Index()
    {
        var kullanicilar = await _userManager.Users
            .Include(u => u.Firma)
            .OrderBy(u => u.Ad)
            .ThenBy(u => u.Soyad)
            .ToListAsync();

        var modelList = new List<KullaniciYonetimViewModel>();

        foreach (var kullanici in kullanicilar)
        {
            var roller = await _userManager.GetRolesAsync(kullanici);
            modelList.Add(new KullaniciYonetimViewModel
            {
                Id = kullanici.Id,
                AdSoyad = $"{kullanici.Ad} {kullanici.Soyad}",
                Email = kullanici.Email ?? string.Empty,
                Telefon = kullanici.PhoneNumber,
                Roller = roller,
                FirmaId = kullanici.FirmaId,
                FirmaAdi = kullanici.Firma?.Ad
            });
        }

        ViewBag.Firmalar = new SelectList(
            await _context.Firmalar.OrderBy(f => f.Ad).Select(f => new { f.Id, f.Ad }).ToListAsync(), "Id", "Ad");
        return View(modelList);
    }

    // POST: Admin/Kullanicilar/RolDegistir
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RolDegistir(string id)
    {
        if (string.IsNullOrEmpty(id)) return NotFound();

        var kullanici = await _userManager.FindByIdAsync(id);
        if (kullanici == null) return NotFound();

        var girisYapanKullanici = await _userManager.GetUserAsync(User);
        if (girisYapanKullanici != null && girisYapanKullanici.Id == kullanici.Id)
        {
            TempData["Hata"] = "Kendi yöneticilik rolünüzü kaldıramazsınız.";
            return RedirectToAction(nameof(Index));
        }

        var adminMi = await _userManager.IsInRoleAsync(kullanici, "Admin");

        if (adminMi)
        {
            await _userManager.RemoveFromRoleAsync(kullanici, "Admin");
            _gunluk.LogInformation("Admin rolü alındı: {Eposta} ({Yapan} tarafından)", kullanici.Email, User.Identity?.Name);
            TempData["Mesaj"] = $"{kullanici.Ad} {kullanici.Soyad} kullanıcısından Admin rolü alındı.";
        }
        else
        {
            await _userManager.AddToRoleAsync(kullanici, "Admin");
            _gunluk.LogInformation("Admin rolü verildi: {Eposta} ({Yapan} tarafından)", kullanici.Email, User.Identity?.Name);
            TempData["Mesaj"] = $"{kullanici.Ad} {kullanici.Soyad} kullanıcısına Admin rolü verildi.";
        }

        return RedirectToAction(nameof(Index));
    }

    // POST: Admin/Kullanicilar/FirmaYetkilisiYap — kullanıcıya Firma Yetkilisi rolü verir ve firmasını atar.
    // Firması değiştirilecek yetkili için de kullanılır.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> FirmaYetkilisiYap(string id, int? firmaId)
    {
        var kullanici = await _userManager.FindByIdAsync(id ?? string.Empty);
        if (kullanici == null) return NotFound();

        var firma = firmaId == null ? null : await _context.Firmalar.FindAsync(firmaId);
        if (firma == null)
        {
            TempData["Hata"] = "Firma yetkilisi yapmak için bir firma seçin.";
            return RedirectToAction(nameof(Index));
        }

        kullanici.FirmaId = firma.Id;
        await _userManager.UpdateAsync(kullanici);
        if (!await _userManager.IsInRoleAsync(kullanici, Roller.FirmaYetkilisi))
        {
            await _userManager.AddToRoleAsync(kullanici, Roller.FirmaYetkilisi);
        }

        _gunluk.LogInformation("Firma yetkilisi atandı: {Eposta} → {Firma} ({Yapan} tarafından)",
            kullanici.Email, firma.Ad, User.Identity?.Name);
        TempData["Mesaj"] = $"{kullanici.AdSoyad}, {firma.Ad} firmasının yetkilisi yapıldı. " +
                            "Firma paneli, kullanıcı bir sonraki girişinde menüsünde görünür.";
        return RedirectToAction(nameof(Index));
    }

    // POST: Admin/Kullanicilar/FirmaYetkisiniKaldir — rolü ve firma bağlantısını kaldırır.
    // Firma paneli her istekte FirmaId'ye baktığı için erişim hemen kesilir.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> FirmaYetkisiniKaldir(string id)
    {
        var kullanici = await _userManager.FindByIdAsync(id ?? string.Empty);
        if (kullanici == null) return NotFound();

        kullanici.FirmaId = null;
        await _userManager.UpdateAsync(kullanici);
        await _userManager.RemoveFromRoleAsync(kullanici, Roller.FirmaYetkilisi);
        _gunluk.LogInformation("Firma yetkisi kaldırıldı: {Eposta} ({Yapan} tarafından)", kullanici.Email, User.Identity?.Name);

        TempData["Mesaj"] = $"{kullanici.AdSoyad} kullanıcısının firma yetkisi kaldırıldı.";
        return RedirectToAction(nameof(Index));
    }
}
