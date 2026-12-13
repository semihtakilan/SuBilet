using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SuBilet.Data;
using SuBilet.Models;

namespace SuBilet.ViewComponents;

// Fiyat, en yakın seferlerin olduğu gündeki en düşük fiyattır; karttaki bağlantı da o günü açar
public record PopulerGuzergah(int KalkisSehirId, string Kalkis, int VarisSehirId, string Varis, DateTime Tarih, decimal Fiyat);

// Ana sayfadaki popüler güzergâhlar: son 90 günde en çok bilet satılan güzergâhlar.
// Yalnızca satışta seferi olanlar gösterilir; böylece tıklayan kullanıcı boş sonuçla karşılaşmaz.
public class PopulerGuzergahlarViewComponent : ViewComponent
{
    private const int Adet = 6;
    private const int SatisGunu = 90;

    private readonly AppDbContext _context;

    public PopulerGuzergahlarViewComponent(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var simdi = DateTime.Now;

        var gunler = await _context.Seferler
            .AsNoTracking()
            .Where(s => s.Durum == SeferDurumu.Aktif && s.KalkisZamani > simdi)
            .GroupBy(s => new
            {
                KalkisId = s.KalkisSehirId!.Value,
                Kalkis = s.KalkisSehir!.Ad,
                VarisId = s.VarisSehirId!.Value,
                Varis = s.VarisSehir!.Ad,
                Gun = s.KalkisZamani!.Value.Date
            })
            .Select(g => new { g.Key, Fiyat = g.Min(s => s.Fiyat) ?? 0m })
            .ToListAsync();

        var satisBaslangici = simdi.AddDays(-SatisGunu);
        var satislar = await _context.Biletler
            .Where(b => b.Durum == BiletDurumu.Aktif && b.SatisTarihi >= satisBaslangici)
            .GroupBy(b => new { KalkisId = b.Sefer!.KalkisSehirId!.Value, VarisId = b.Sefer.VarisSehirId!.Value })
            .Select(g => new { g.Key, Adet = g.Count() })
            .ToDictionaryAsync(g => (g.Key.KalkisId, g.Key.VarisId), g => g.Adet);

        var guzergahlar = gunler
            .GroupBy(g => (g.Key.KalkisId, g.Key.VarisId))
            .Select(g => g.MinBy(x => x.Key.Gun)!)
            .OrderByDescending(g => satislar.GetValueOrDefault((g.Key.KalkisId, g.Key.VarisId)))
            .ThenBy(g => g.Key.Gun)
            .ThenBy(g => g.Key.KalkisId)
            .Take(Adet)
            .Select(g => new PopulerGuzergah(g.Key.KalkisId, g.Key.Kalkis, g.Key.VarisId, g.Key.Varis, g.Key.Gun, g.Fiyat))
            .ToList();

        return View(guzergahlar);
    }
}
