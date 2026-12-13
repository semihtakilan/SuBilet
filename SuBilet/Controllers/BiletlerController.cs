using System.Globalization;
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
    private static readonly CultureInfo Turkce = new("tr-TR");

    private readonly AppDbContext _context;
    private readonly BiletIptalServisi _biletIptalServisi;
    private readonly BiletPdfServisi _biletPdfServisi;

    public BiletlerController(AppDbContext context, BiletIptalServisi biletIptalServisi, BiletPdfServisi biletPdfServisi)
    {
        _context = context;
        _biletIptalServisi = biletIptalServisi;
        _biletPdfServisi = biletPdfServisi;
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

        model.Sorgulandi = true;
        model.Bilet = await PnrIleBulAsync(model.PnrKodu, model.YolcuSoyad);
        return View(model);
    }

    // GET /Biletler/PdfIndir/5 (giriş yapan kullanıcının bileti)
    // ya da /Biletler/PdfIndir?pnr=A7K9P2&soyad=ERDEM (üye olmadan)
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> PdfIndir(int? id, string? pnr, string? soyad)
    {
        BiletSatiri? bilet = null;
        if (id.HasValue)
        {
            // Oturum düşmüşse giriş sayfasına yönlendirilir
            if (User.Identity?.IsAuthenticated != true)
            {
                return Challenge();
            }
            bilet = await KullanicininBiletleri().FirstOrDefaultAsync(b => b.Id == id.Value);
        }
        else if (!string.IsNullOrWhiteSpace(pnr) && !string.IsNullOrWhiteSpace(soyad))
        {
            bilet = await PnrIleBulAsync(pnr, soyad);
        }

        if (bilet == null)
        {
            return NotFound();
        }

        return File(_biletPdfServisi.Olustur(bilet), "application/pdf", $"SuBilet_{bilet.PnrKodu}.pdf");
    }

    private string? KullaniciId() => User.FindFirstValue(ClaimTypes.NameIdentifier);

    private IQueryable<BiletSatiri> KullanicininBiletleri()
    {
        var kullaniciId = KullaniciId();
        return BiletSatirlari(_context.Biletler.Where(b => b.KullaniciId == kullaniciId));
    }

    // Üye olmadan sorgulama: PNR ve yolcu soyadı birlikte eşleşmelidir.
    // PNR bir koddur, harfleri Türkçe kurala göre büyütülmez; soyad ise i/İ ve ı/I farkı için tr-TR ile karşılaştırılır.
    private async Task<BiletSatiri?> PnrIleBulAsync(string pnr, string soyad)
    {
        var pnrKodu = pnr.Trim().ToUpperInvariant();
        var bilet = await BiletSatirlari(_context.Biletler.Where(b => b.PnrKodu == pnrKodu)).FirstOrDefaultAsync();
        return bilet != null && BuyukHarf(bilet.YolcuSoyad) == BuyukHarf(soyad) ? bilet : null;
    }

    private static string BuyukHarf(string metin) => metin.Trim().ToUpper(Turkce);

    private static IQueryable<BiletSatiri> BiletSatirlari(IQueryable<Bilet> biletler) =>
        biletler
            .AsNoTracking()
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
