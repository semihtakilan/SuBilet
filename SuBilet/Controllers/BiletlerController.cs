using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SuBilet.Data;
using SuBilet.Models;
using SuBilet.Models.ViewModels;
using SuBilet.Servisler;

namespace SuBilet.Controllers;

// Bilet onay sayfası ve "Biletlerim". Kullanıcı yalnızca kendi satın aldığı biletleri görür.
[Authorize]
public class BiletlerController : Controller
{
    private readonly AppDbContext _context;
    private readonly BiletIptalServisi _biletIptalServisi;

    public BiletlerController(AppDbContext context, BiletIptalServisi biletIptalServisi)
    {
        _context = context;
        _biletIptalServisi = biletIptalServisi;
    }

    // GET /Biletler?sekme=Gecmis — Biletlerim: aktif, geçmiş ve iptal edilmiş biletler
    [HttpGet]
    public async Task<IActionResult> Index(BiletGrubu sekme = BiletGrubu.Aktif)
    {
        var biletler = await KullanicininBiletleri().ToListAsync();
        var simdi = DateTime.Now;

        var model = new BiletlerimViewModel
        {
            SeciliSekme = Enum.IsDefined(sekme) ? sekme : BiletGrubu.Aktif,
            // Yaklaşan yolculuk en üstte; geçmiş ve iptal edilenlerde en yenisi en üstte
            Aktif = biletler.Where(b => b.Grup(simdi) == BiletGrubu.Aktif)
                .OrderBy(b => b.KalkisZamani).ThenBy(b => b.KoltukNo).ToList(),
            Gecmis = biletler.Where(b => b.Grup(simdi) == BiletGrubu.Gecmis)
                .OrderByDescending(b => b.KalkisZamani).ThenBy(b => b.KoltukNo).ToList(),
            Iptal = biletler.Where(b => b.Grup(simdi) == BiletGrubu.Iptal)
                .OrderByDescending(b => b.KalkisZamani).ThenBy(b => b.KoltukNo).ToList()
        };

        return View(model);
    }

    // GET /Biletler/Onay/5 — ödemeden sonra satın alınan biletler ve PNR kodları
    [HttpGet]
    public async Task<IActionResult> Onay(int id)
    {
        var kullaniciId = KullaniciId();
        var odeme = await _context.Odemeler
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == id && o.KullaniciId == kullaniciId);

        if (odeme == null)
        {
            return NotFound();
        }

        var biletler = await KullanicininBiletleri()
            .Where(b => b.OdemeId == id)
            .OrderBy(b => b.KoltukNo)
            .ToListAsync();

        if (biletler.Count == 0)
        {
            return NotFound();
        }

        return View(new BiletOnayViewModel
        {
            OdemeId = odeme.Id,
            ToplamTutar = odeme.ToplamTutar,
            KartSonDortHane = odeme.KartSonDortHane,
            OdemeTarihi = odeme.OdemeTarihi,
            OdemeDurumu = odeme.Durum,
            Biletler = biletler
        });
    }

    // POST /Biletler/Iptal/5 — kalkıştan en az 1 saat öncesine kadar bilet iptali
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Iptal(int id)
    {
        var (basarili, mesaj) = await _biletIptalServisi.IptalEtAsync(KullaniciId()!, id);
        TempData[basarili ? "Mesaj" : "Hata"] = mesaj;
        return RedirectToAction(nameof(Index), new { sekme = basarili ? BiletGrubu.Iptal : BiletGrubu.Aktif });
    }

    private string? KullaniciId() => User.FindFirstValue(ClaimTypes.NameIdentifier);

    private IQueryable<BiletSatiri> KullanicininBiletleri()
    {
        var kullaniciId = KullaniciId();
        return _context.Biletler
            .AsNoTracking()
            .Where(b => b.KullaniciId == kullaniciId)
            .Select(b => new BiletSatiri
            {
                Id = b.Id,
                OdemeId = b.OdemeId,
                PnrKodu = b.PnrKodu,
                KoltukNo = b.KoltukNo,
                YolcuAd = b.YolcuAd,
                YolcuSoyad = b.YolcuSoyad,
                Cinsiyet = b.Cinsiyet,
                Ucret = b.Ucret,
                Durum = b.Durum,
                SatisTarihi = b.SatisTarihi,
                FirmaAdi = b.Sefer!.Firma!.Ad,
                KalkisYeri = b.Sefer.KalkisSehir!.Ad,
                VarisYeri = b.Sefer.VarisSehir!.Ad,
                KalkisZamani = b.Sefer.KalkisZamani ?? DateTime.MinValue,
                VarisZamani = b.Sefer.TahminiVarisZamani ?? b.Sefer.KalkisZamani ?? DateTime.MinValue,
                SeferDurumu = b.Sefer.Durum
            });
    }

    // GET /Biletler/Sorgula — üye olmadan PNR + soyadı ile bilet sorgulama ekranı
    [HttpGet]
    [AllowAnonymous]
    public IActionResult Sorgula()
    {
        return View(new PnrSorgulaViewModel());
    }

    // POST /Biletler/Sorgula — PNR ve yolcu soyadı eşleşirse bileti getirir
    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Sorgula(PnrSorgulaViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var tr = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
        var arananPnr = model.PnrKodu.Trim().ToUpper(tr);
        var arananSoyad = model.YolcuSoyad.Trim().ToUpper(tr);

        model.PnrKodu = arananPnr;
        model.Sorgulandi = true;

        var adayBilet = await _context.Biletler
            .AsNoTracking()
            .Where(b => b.PnrKodu == arananPnr)
            .Select(b => new BiletSatiri
            {
                Id = b.Id,
                OdemeId = b.OdemeId,
                PnrKodu = b.PnrKodu,
                KoltukNo = b.KoltukNo,
                YolcuAd = b.YolcuAd,
                YolcuSoyad = b.YolcuSoyad,
                Cinsiyet = b.Cinsiyet,
                Ucret = b.Ucret,
                Durum = b.Durum,
                SatisTarihi = b.SatisTarihi,
                FirmaAdi = b.Sefer!.Firma!.Ad,
                KalkisYeri = b.Sefer.KalkisSehir!.Ad,
                VarisYeri = b.Sefer.VarisSehir!.Ad,
                KalkisZamani = b.Sefer.KalkisZamani ?? DateTime.MinValue,
                VarisZamani = b.Sefer.TahminiVarisZamani ?? b.Sefer.KalkisZamani ?? DateTime.MinValue,
                SeferDurumu = b.Sefer.Durum
            })
            .FirstOrDefaultAsync();

        // Türkçe büyük/küçük harf (i/İ, ı/I) uyumu için soyadı C# tarafında tr-TR ile karşılaştırılır
        if (adayBilet != null && adayBilet.YolcuSoyad.Trim().ToUpper(tr) == arananSoyad)
        {
            model.Bilet = adayBilet;
        }

        return View(model);
    }
}
