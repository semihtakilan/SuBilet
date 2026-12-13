using Microsoft.AspNetCore.Mvc;
using SuBilet.Servisler;

namespace SuBilet.Areas.Admin.Controllers;

// Satış raporu: /Admin/Rapor?baslangic=2026-12-01&bitis=2026-12-31
public class RaporController : AdminControllerBase
{
    private const int VarsayilanGun = 30;
    private const int EnFazlaGun = 92;

    private readonly RaporServisi _raporServisi;

    public RaporController(RaporServisi raporServisi)
    {
        _raporServisi = raporServisi;
    }

    // Tarih verilmezse bugün dahil son 30 gün gösterilir
    [HttpGet]
    public async Task<IActionResult> Index(DateOnly? baslangic, DateOnly? bitis)
    {
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        var son = bitis ?? bugun;
        var ilk = baslangic ?? (GecerliYil(son) ? son.AddDays(1 - VarsayilanGun) : son);

        var hata = !ModelState.IsValid || !GecerliYil(ilk) || !GecerliYil(son) ? "Geçerli bir tarih girin."
            : ilk > son ? "Başlangıç tarihi bitiş tarihinden sonra olamaz."
            : son.DayNumber - ilk.DayNumber + 1 > EnFazlaGun ? $"En fazla {EnFazlaGun} günlük rapor alınabilir."
            : null;

        if (hata != null)
        {
            ViewData["RaporHatasi"] = $"{hata} Son {VarsayilanGun} gün gösteriliyor.";
            (ilk, son) = (bugun.AddDays(1 - VarsayilanGun), bugun);
        }

        return View(await _raporServisi.OlusturAsync(ilk, son));
    }

    // 0001 ya da 9999 gibi uç yıllarda gün ekleyip çıkarmak taşma hatası verir
    private static bool GecerliYil(DateOnly tarih) => tarih.Year is >= 2000 and <= 2100;
}
