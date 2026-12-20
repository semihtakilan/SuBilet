using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SuBilet.Data;
using SuBilet.Dogrulama;
using SuBilet.Models;
using SuBilet.Models.ViewModels;
using SuBilet.Servisler;

namespace SuBilet.Areas.FirmaPaneli.Controllers;

// Firmanın kendi seferleri ve sefer bazında yolcu/doluluk listesi.
// Firma formdan alınmaz; otobüs yalnızca firmanın otobüslerinden seçilebilir.
public class SeferlerController : FirmaControllerBase
{
    private readonly BiletIptalServisi _biletIptalServisi;

    public SeferlerController(AppDbContext context, BiletIptalServisi biletIptalServisi) : base(context)
    {
        _biletIptalServisi = biletIptalServisi;
    }

    // GET /FirmaPaneli/Seferler?gecmis=true
    public async Task<IActionResult> Index(bool gecmis = false)
    {
        var simdi = DateTime.Now;
        var sorgu = SeferSatirlari();
        sorgu = gecmis
            ? sorgu.Where(s => s.KalkisZamani < simdi).OrderByDescending(s => s.KalkisZamani)
            : sorgu.Where(s => s.KalkisZamani >= simdi).OrderBy(s => s.KalkisZamani);

        return View(new FirmaSeferListesiViewModel { Gecmis = gecmis, Seferler = await sorgu.ToListAsync() });
    }

    // GET /FirmaPaneli/Seferler/Yolcular/5 — seferin yolcu listesi ve doluluğu
    public async Task<IActionResult> Yolcular(int id)
    {
        var sefer = await SeferSatirlari().FirstOrDefaultAsync(s => s.Id == id);
        if (sefer == null) return NotFound();

        var biletler = Context.Biletler.AsNoTracking().Where(b => b.SeferId == id);
        return View(new SeferYolculariViewModel
        {
            Sefer = sefer,
            KoltukDuzeni = await Context.Seferler.Where(s => s.Id == id)
                .Select(s => s.Otobus!.KoltukDuzeni ?? KoltukDuzeni.IkiArtiIki).FirstAsync(),
            Yolcular = await biletler
                .Where(b => b.Durum == BiletDurumu.Aktif)
                .OrderBy(b => b.KoltukNo)
                .Select(b => new SeferYolcuSatiri
                {
                    KoltukNo = b.KoltukNo,
                    AdSoyad = b.YolcuAd + " " + b.YolcuSoyad,
                    Cinsiyet = b.Cinsiyet,
                    TcKimlikNo = b.TcKimlikNo,
                    PnrKodu = b.PnrKodu,
                    Ucret = b.Ucret,
                    SatisTarihi = b.SatisTarihi
                })
                .ToListAsync(),
            IptalEdilenBilet = await biletler.CountAsync(b => b.Durum == BiletDurumu.Iptal)
        });
    }

    public async Task<IActionResult> Ekle()
    {
        await FormVerisiniYukleAsync(null, kilitli: false);
        return View("Form", new Sefer());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Ekle(Sefer sefer)
    {
        sefer.Id = 0;
        sefer.FirmaId = FirmaId;
        sefer.Durum = SeferDurumu.Aktif;
        ModelState.Remove(nameof(Sefer.FirmaId));
        await OtobusKontrolAsync(sefer.OtobusId);
        SeferValidator.Dogrula(sefer, ModelState, isNew: true);

        if (!ModelState.IsValid)
        {
            await FormVerisiniYukleAsync(sefer, kilitli: false);
            return View("Form", sefer);
        }

        Context.Seferler.Add(sefer);
        await Context.SaveChangesAsync();
        TempData["Mesaj"] = "Sefer eklendi.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Duzenle(int id)
    {
        var sefer = await FirmaninSeferiAsync(id);
        if (sefer == null) return NotFound();

        await FormVerisiniYukleAsync(sefer, kilitli: await AktifBiletVarMiAsync(id));
        return View("Form", sefer);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Duzenle(int id, Sefer form)
    {
        var sefer = await FirmaninSeferiAsync(id);
        if (sefer == null) return NotFound();

        form.Id = id;
        form.FirmaId = FirmaId;
        ModelState.Remove(nameof(Sefer.FirmaId));
        await OtobusKontrolAsync(form.OtobusId);
        SeferValidator.Dogrula(form, ModelState, isNew: false);

        // Satılmış bileti olan seferin güzergâhı ve otobüsü değişirse yolcuların bileti geçersiz olur
        var kilitli = await AktifBiletVarMiAsync(id);
        if (kilitli && (form.OtobusId != sefer.OtobusId ||
                        form.KalkisSehirId != sefer.KalkisSehirId ||
                        form.VarisSehirId != sefer.VarisSehirId))
        {
            ModelState.AddModelError(string.Empty,
                "Satılmış bileti olan seferin otobüsü ve güzergâhı değiştirilemez. Gerekirse seferi iptal edin.");
        }

        if (!ModelState.IsValid)
        {
            await FormVerisiniYukleAsync(form, kilitli);
            return View("Form", form);
        }

        // Sefer iptal edilirse biletleri de iptal edilip ödemeleri iade edilir; hepsi tek transaction'da
        await using var transaction = await Context.Database.BeginTransactionAsync();
        var iptalEdilenBilet = form.Durum == SeferDurumu.Iptal && sefer.Durum != SeferDurumu.Iptal
            ? await _biletIptalServisi.SeferinBiletleriniIptalEtAsync(id)
            : 0;

        sefer.OtobusId = form.OtobusId;
        sefer.KalkisSehirId = form.KalkisSehirId;
        sefer.VarisSehirId = form.VarisSehirId;
        sefer.KalkisZamani = form.KalkisZamani;
        sefer.TahminiVarisZamani = form.TahminiVarisZamani;
        sefer.Fiyat = form.Fiyat;
        sefer.Durum = form.Durum;
        await Context.SaveChangesAsync();
        await transaction.CommitAsync();

        TempData["Mesaj"] = iptalEdilenBilet > 0
            ? $"Sefer iptal edildi; {iptalEdilenBilet} yolcunun bileti iptal edilip ücreti iade edildi."
            : "Sefer güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Sil(int id)
    {
        var sefer = await SeferSatirlari().FirstOrDefaultAsync(s => s.Id == id);
        return sefer == null ? NotFound() : View(sefer);
    }

    [HttpPost, ActionName("Sil")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SilOnay(int id)
    {
        var sefer = await FirmaninSeferiAsync(id);
        if (sefer == null) return NotFound();

        // İptal edilmiş biletler de ödeme kaydına bağlı olduğu için bileti olan sefer silinmez
        if (await Context.Biletler.AnyAsync(b => b.SeferId == id))
        {
            TempData["Hata"] = "Bu sefere bilet satıldığı için silinemez; seferi iptal edebilirsiniz.";
            return RedirectToAction(nameof(Index));
        }

        Context.Seferler.Remove(sefer);
        await Context.SaveChangesAsync();
        TempData["Mesaj"] = "Sefer silindi.";
        return RedirectToAction(nameof(Index));
    }

    private Task<Sefer?> FirmaninSeferiAsync(int id) =>
        Context.Seferler.FirstOrDefaultAsync(s => s.Id == id && s.FirmaId == FirmaId);

    private Task<bool> AktifBiletVarMiAsync(int seferId) =>
        Context.Biletler.AnyAsync(b => b.SeferId == seferId && b.Durum == BiletDurumu.Aktif);

    private async Task OtobusKontrolAsync(int? otobusId)
    {
        if (otobusId.HasValue && !await Context.Otobusler.AnyAsync(o => o.Id == otobusId && o.FirmaId == FirmaId))
        {
            ModelState.AddModelError(nameof(Sefer.OtobusId), "Seçilen otobüs firmanıza ait değil.");
        }
    }

    private async Task FormVerisiniYukleAsync(Sefer? sefer, bool kilitli)
    {
        var otobusler = await Context.Otobusler
            .Where(o => o.FirmaId == FirmaId)
            .OrderBy(o => o.Plaka)
            .ToListAsync();
        ViewBag.Otobusler = new SelectList(
            otobusler.Select(o => new { o.Id, Ad = $"{o.Plaka} ({o.KoltukDuzeni?.Ad()}, {o.KoltukSayisi} koltuk)" }),
            "Id", "Ad", sefer?.OtobusId);

        var sehirler = await Context.Sehirler.OrderBy(s => s.Ad).Select(s => new { s.Id, s.Ad }).ToListAsync();
        ViewBag.KalkisSehirleri = new SelectList(sehirler, "Id", "Ad", sefer?.KalkisSehirId);
        ViewBag.VarisSehirleri = new SelectList(sehirler, "Id", "Ad", sefer?.VarisSehirId);
        ViewBag.Kilitli = kilitli;
    }
}
