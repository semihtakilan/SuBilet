using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SuBilet.Data;
using SuBilet.Models;
using SuBilet.Models.ViewModels;

namespace SuBilet.Areas.FirmaPaneli.Controllers;

// Firma paneli ana sayfası: /FirmaPaneli
public class PanelController : FirmaControllerBase
{
    public PanelController(AppDbContext context) : base(context)
    {
    }

    public async Task<IActionResult> Index()
    {
        var simdi = DateTime.Now;
        var yaklasanlar = await SeferSatirlari()
            .Where(s => s.Durum == SeferDurumu.Aktif && s.KalkisZamani >= simdi)
            .OrderBy(s => s.KalkisZamani)
            .ToListAsync();

        return View(new FirmaPanelViewModel
        {
            OtobusSayisi = await Context.Otobusler.CountAsync(o => o.FirmaId == FirmaId),
            YaklasanSeferSayisi = yaklasanlar.Count,
            AktifBiletSayisi = yaklasanlar.Sum(s => s.SatilanKoltuk),
            YaklasanCiro = yaklasanlar.Sum(s => s.Ciro),
            YaklasanSeferler = yaklasanlar.Take(10).ToList()
        });
    }
}
