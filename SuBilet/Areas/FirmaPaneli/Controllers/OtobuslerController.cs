using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SuBilet.Data;
using SuBilet.Models;
using SuBilet.Servisler;

namespace SuBilet.Areas.FirmaPaneli.Controllers;

// Firmanın kendi otobüsleri. Firma formdan alınmaz, her zaman yetkilinin firmasıdır;
// başka firmanın otobüsüne ait bir Id gelirse 404 döner.
public class OtobuslerController : FirmaControllerBase
{
    public OtobuslerController(AppDbContext context) : base(context)
    {
    }

    public async Task<IActionResult> Index()
    {
        var otobusler = await Context.Otobusler
            .AsNoTracking()
            .Include(o => o.Seferler)
            .Where(o => o.FirmaId == FirmaId)
            .OrderBy(o => o.Plaka)
            .ToListAsync();

        return View(otobusler);
    }

    public IActionResult Ekle() => View("Form", new Otobus { KoltukSayisi = 40, KoltukDuzeni = KoltukDuzeni.IkiArtiBir });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Ekle(Otobus otobus, List<string>? secilenOzellikler)
    {
        otobus.Id = 0;
        otobus.FirmaId = FirmaId;
        ModelState.Remove(nameof(Otobus.FirmaId));
        otobus.Plaka = OtobusKurallari.PlakaDuzenle(otobus.Plaka);
        otobus.Ozellikler = OtobusKurallari.OzellikleriAyikla(secilenOzellikler);
        await PlakaKontrolAsync(otobus.Id, otobus.Plaka);

        if (!ModelState.IsValid)
        {
            return View("Form", otobus);
        }

        Context.Otobusler.Add(otobus);
        await Context.SaveChangesAsync();
        TempData["Mesaj"] = $"{otobus.Plaka} plakalı otobüs eklendi.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Duzenle(int id)
    {
        var otobus = await FirmaninOtobusuAsync(id);
        return otobus == null ? NotFound() : View("Form", otobus);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Duzenle(int id, Otobus form, List<string>? secilenOzellikler)
    {
        var otobus = await FirmaninOtobusuAsync(id);
        if (otobus == null) return NotFound();

        ModelState.Remove(nameof(Otobus.FirmaId));
        form.Id = id;
        form.FirmaId = FirmaId;
        form.Plaka = OtobusKurallari.PlakaDuzenle(form.Plaka);
        form.Ozellikler = OtobusKurallari.OzellikleriAyikla(secilenOzellikler);
        await PlakaKontrolAsync(id, form.Plaka);

        // Satılmış koltukların yeri değişmesin: yaklaşan seferinde aktif bilet olan otobüsün
        // koltuk düzeni ve sayısı değiştirilemez
        var koltukDegisti = form.KoltukDuzeni != otobus.KoltukDuzeni || form.KoltukSayisi != otobus.KoltukSayisi;
        if (koltukDegisti && await Context.Biletler.AnyAsync(b =>
                b.Sefer!.OtobusId == id && b.Durum == BiletDurumu.Aktif && b.Sefer.KalkisZamani > DateTime.Now))
        {
            ModelState.AddModelError(string.Empty,
                "Bu otobüsün yaklaşan seferlerinde satılmış bilet var; koltuk düzeni ve koltuk sayısı değiştirilemez.");
        }

        if (!ModelState.IsValid)
        {
            return View("Form", form);
        }

        otobus.Plaka = form.Plaka;
        otobus.KoltukDuzeni = form.KoltukDuzeni;
        otobus.KoltukSayisi = form.KoltukSayisi;
        otobus.Ozellikler = form.Ozellikler;
        await Context.SaveChangesAsync();
        TempData["Mesaj"] = $"{otobus.Plaka} plakalı otobüs güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Sil(int id)
    {
        var otobus = await FirmaninOtobusuAsync(id);
        return otobus == null ? NotFound() : View(otobus);
    }

    [HttpPost, ActionName("Sil")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SilOnay(int id)
    {
        var otobus = await FirmaninOtobusuAsync(id);
        if (otobus == null) return NotFound();

        if (await Context.Seferler.AnyAsync(s => s.OtobusId == id))
        {
            TempData["Hata"] = "Bu otobüse atanmış seferler bulunduğu için silinemez.";
            return RedirectToAction(nameof(Index));
        }

        Context.Otobusler.Remove(otobus);
        await Context.SaveChangesAsync();
        TempData["Mesaj"] = $"{otobus.Plaka} plakalı otobüs silindi.";
        return RedirectToAction(nameof(Index));
    }

    private Task<Otobus?> FirmaninOtobusuAsync(int id) =>
        Context.Otobusler.FirstOrDefaultAsync(o => o.Id == id && o.FirmaId == FirmaId);

    // Plaka tüm firmalarda benzersizdir
    private async Task PlakaKontrolAsync(int id, string plaka)
    {
        if (await Context.Otobusler.AnyAsync(o => o.Id != id && o.Plaka == plaka))
        {
            ModelState.AddModelError(nameof(Otobus.Plaka), "Bu plakaya sahip başka bir otobüs zaten kayıtlı.");
        }
    }
}
