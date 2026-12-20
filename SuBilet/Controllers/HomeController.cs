using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SuBilet.Data;
using SuBilet.Models;
using SuBilet.Models.ViewModels;

namespace SuBilet.Controllers;

public class HomeController : Controller
{
    private readonly AppDbContext _context;

    public HomeController(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index()
    {
        var arama = new SeferAramaViewModel { Tarih = DateTime.Today };
        await SehirleriDoldurAsync(arama);
        return View(arama);
    }

    public IActionResult Gizlilik()
    {
        return View();
    }

    private async Task SehirleriDoldurAsync(SeferAramaViewModel arama)
    {
        // Türkçe alfabeye göre sıralamak için sıralama bellekte yapılır (Ç, Ş, İ doğru yere gelsin).
        var sehirler = (await _context.Sehirler.ToListAsync())
            .OrderBy(s => s.Ad, StringComparer.Create(new CultureInfo("tr-TR"), false));
        arama.Sehirler = new SelectList(sehirler, "Id", "Ad");
    }
}
