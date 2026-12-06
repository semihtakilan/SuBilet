using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using SuBilet.Data;
using SuBilet.Models;
using SuBilet.Models.ViewModels;

namespace SuBilet.Areas.FirmaPaneli.Controllers;

// Firma paneli: /FirmaPaneli/{controller}/{action}/{id?}
// Firma Yetkilisi yalnızca kendi firmasının otobüs ve seferlerini görür ve değiştirir.
// Firma, çerezdeki bir bilgiden değil, her istekte veritabanındaki FirmaId'den alınır;
// yönetici yetkiyi kaldırınca erişim hemen kesilir. Alt sınıflar her sorguyu FirmaId ile süzmelidir.
[Area("FirmaPaneli")]
[Authorize(Roles = Roller.FirmaYetkilisi)]
public abstract class FirmaControllerBase : Controller
{
    protected readonly AppDbContext Context;

    protected FirmaControllerBase(AppDbContext context)
    {
        Context = context;
    }

    protected int FirmaId { get; private set; }

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var kullaniciId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var firma = await Context.Users
            .Where(u => u.Id == kullaniciId)
            .Select(u => u.Firma)
            .FirstOrDefaultAsync();

        if (firma == null)
        {
            TempData["Hata"] = "Hesabınıza bağlı bir firma bulunmuyor. Firma atanması için yöneticiyle iletişime geçin.";
            context.Result = RedirectToAction("ErisimEngellendi", "Hesap", new { area = "" });
            return;
        }

        FirmaId = firma.Id;
        ViewData["FirmaAdi"] = firma.Ad;
        await next();
    }

    // Firmanın seferleri, satılan koltuk sayısı ve cirosuyla (yalnızca aktif biletler sayılır)
    protected IQueryable<SeferDolulukSatiri> SeferSatirlari() =>
        Context.Seferler
            .AsNoTracking()
            .Where(s => s.FirmaId == FirmaId)
            .Select(s => new SeferDolulukSatiri
            {
                Id = s.Id,
                KalkisYeri = s.KalkisSehir!.Ad,
                VarisYeri = s.VarisSehir!.Ad,
                KalkisZamani = s.KalkisZamani ?? DateTime.MinValue,
                VarisZamani = s.TahminiVarisZamani ?? DateTime.MinValue,
                Plaka = s.Otobus!.Plaka,
                KoltukSayisi = s.Otobus.KoltukSayisi ?? 0,
                Fiyat = s.Fiyat ?? 0m,
                Durum = s.Durum,
                SatilanKoltuk = s.Biletler.Count(b => b.Durum == BiletDurumu.Aktif),
                Ciro = s.Biletler.Where(b => b.Durum == BiletDurumu.Aktif).Sum(b => b.Ucret),
                BiletVarMi = s.Biletler.Any()
            });
}
