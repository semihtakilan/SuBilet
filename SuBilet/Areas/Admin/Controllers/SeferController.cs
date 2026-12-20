using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SuBilet.Data;
using SuBilet.Dogrulama;
using SuBilet.Models;
using SuBilet.Servisler;

namespace SuBilet.Areas.Admin.Controllers;

public class SeferController : AdminControllerBase
{
    private readonly AppDbContext _context;
    private readonly BiletIptalServisi _biletIptalServisi;

    public SeferController(AppDbContext context, BiletIptalServisi biletIptalServisi)
    {
        _context = context;
        _biletIptalServisi = biletIptalServisi;
    }

    public async Task<IActionResult> Index()
    {
        var seferler = await _context.Seferler
            .Include(s => s.Firma)
            .Include(s => s.Otobus)
            .Include(s => s.KalkisSehir)
            .Include(s => s.VarisSehir)
            .ToListAsync();

        return View(seferler);
    }

    public IActionResult Create()
    {
        DropdownlariYukle();
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Sefer sefer)
    {
        if (sefer.FirmaId.HasValue && sefer.OtobusId.HasValue)
        {
            var otobus = await _context.Otobusler.FindAsync(sefer.OtobusId);
            if (otobus != null && otobus.FirmaId != sefer.FirmaId)
            {
                ModelState.AddModelError("OtobusId", "Seçilen otobüs belirlenen firmaya ait değildir.");
            }
        }

        SeferValidator.Dogrula(sefer, ModelState, isNew: true);

        if (ModelState.IsValid)
        {
            _context.Add(sefer);
            await _context.SaveChangesAsync();
            TempData["Mesaj"] = "Sefer başarıyla oluşturuldu.";
            return RedirectToAction(nameof(Index));
        }

        DropdownlariYukle(sefer);
        return View(sefer);
    }

    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();

        var sefer = await _context.Seferler.FindAsync(id);
        if (sefer == null) return NotFound();

        DropdownlariYukle(sefer);
        return View(sefer);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Sefer sefer)
    {
        if (id != sefer.Id) return NotFound();

        var mevcut = await _context.Seferler.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id);
        if (mevcut == null) return NotFound();

        if (sefer.FirmaId.HasValue && sefer.OtobusId.HasValue)
        {
            var otobus = await _context.Otobusler.FindAsync(sefer.OtobusId);
            if (otobus != null && otobus.FirmaId != sefer.FirmaId)
            {
                ModelState.AddModelError("OtobusId", "Seçilen otobüs belirlenen firmaya ait değildir.");
            }
        }

        SeferValidator.Dogrula(sefer, ModelState, isNew: false);

        // Satılmış bileti olan seferin firması, otobüsü ve güzergâhı değişirse yolcuların bileti geçersiz olur
        // (firma paneli ve API ile aynı kural)
        bool guzergahDegisti = sefer.FirmaId != mevcut.FirmaId || sefer.OtobusId != mevcut.OtobusId ||
                               sefer.KalkisSehirId != mevcut.KalkisSehirId || sefer.VarisSehirId != mevcut.VarisSehirId;
        if (guzergahDegisti && await _context.Biletler.AnyAsync(b => b.SeferId == id && b.Durum == BiletDurumu.Aktif))
        {
            ModelState.AddModelError(string.Empty,
                "Satılmış bileti olan seferin firması, otobüsü ve güzergâhı değiştirilemez. Gerekirse seferi iptal edin.");
        }

        if (ModelState.IsValid)
        {
            // Sefer iptal edilirse biletleri de iptal edilip ödemeleri iade edilir; hepsi tek transaction'da
            await using var transaction = await _context.Database.BeginTransactionAsync();
            var iptalEdilenBilet = sefer.Durum == SeferDurumu.Iptal && mevcut.Durum != SeferDurumu.Iptal
                ? await _biletIptalServisi.SeferinBiletleriniIptalEtAsync(id)
                : 0;

            _context.Update(sefer);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["Mesaj"] = iptalEdilenBilet > 0
                ? $"Sefer iptal edildi; {iptalEdilenBilet} bilet iptal edilip ücretleri iade edildi."
                : "Sefer bilgileri başarıyla güncellendi.";
            return RedirectToAction(nameof(Index));
        }

        DropdownlariYukle(sefer);
        return View(sefer);
    }

    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();

        var sefer = await _context.Seferler
            .Include(s => s.Firma)
            .Include(s => s.Otobus)
            .Include(s => s.KalkisSehir)
            .Include(s => s.VarisSehir)
            .FirstOrDefaultAsync(m => m.Id == id);

        if (sefer == null) return NotFound();

        return View(sefer);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var biletVarMi = await _context.Biletler.AnyAsync(b => b.SeferId == id);
        if (biletVarMi)
        {
            TempData["Hata"] = "Bu sefere ait satılmış bilet(ler) bulunduğu için sefer silinemez.";
            return RedirectToAction(nameof(Index));
        }

        var sefer = await _context.Seferler.FindAsync(id);
        if (sefer != null)
        {
            _context.Seferler.Remove(sefer);
            await _context.SaveChangesAsync();
            TempData["Mesaj"] = "Sefer silindi.";
        }

        return RedirectToAction(nameof(Index));
    }

    private void DropdownlariYukle(Sefer? sefer = null)
    {
        ViewBag.Firmalar = new SelectList(_context.Firmalar, "Id", "Ad", sefer?.FirmaId);
        ViewBag.Otobusler = new SelectList(_context.Otobusler, "Id", "Plaka", sefer?.OtobusId);
        ViewBag.Sehirler = new SelectList(_context.Sehirler, "Id", "Ad", sefer?.KalkisSehirId);
    }
}