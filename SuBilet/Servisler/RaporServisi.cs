using Microsoft.EntityFrameworkCore;
using SuBilet.Data;
using SuBilet.Models;
using SuBilet.Models.ViewModels;

namespace SuBilet.Servisler;

// Yönetim panelindeki satış raporunun sorguları. Gruplama ve toplamlar veritabanında yapılır;
// belleğe yalnızca gün, güzergâh ve firma başına birer satır gelir.
public class RaporServisi
{
    public const int EnFazlaGuzergah = 10;

    private readonly AppDbContext _context;

    public RaporServisi(AppDbContext context)
    {
        _context = context;
    }

    // İki tarih de rapora dahildir
    public async Task<RaporViewModel> OlusturAsync(DateOnly baslangic, DateOnly bitis)
    {
        var ilkAn = baslangic.ToDateTime(TimeOnly.MinValue);
        var sonAn = bitis.AddDays(1).ToDateTime(TimeOnly.MinValue);

        var satislar = _context.Biletler
            .AsNoTracking()
            .Where(b => b.SatisTarihi >= ilkAn && b.SatisTarihi < sonAn);
        var gecerliSatislar = satislar.Where(b => b.Durum == BiletDurumu.Aktif);
        var iptaller = satislar.Where(b => b.Durum == BiletDurumu.Iptal);

        var gunler = await GunlukSatislarAsync(gecerliSatislar, baslangic, bitis);

        return new RaporViewModel
        {
            Baslangic = baslangic,
            Bitis = bitis,
            SatilanBilet = gunler.Sum(g => g.BiletSayisi),
            Ciro = gunler.Sum(g => g.Ciro),
            IptalEdilenBilet = await iptaller.CountAsync(),
            IadeTutari = await iptaller.SumAsync(b => b.Ucret),
            GunlukSatislar = gunler,
            Guzergahlar = await GuzergahlarAsync(gecerliSatislar),
            FirmaDoluluklari = await FirmaDoluluklariAsync(ilkAn, sonAn)
        };
    }

    private static async Task<List<GunlukSatisSatiri>> GunlukSatislarAsync(
        IQueryable<Bilet> satislar, DateOnly baslangic, DateOnly bitis)
    {
        var satisOlanGunler = await satislar
            .GroupBy(b => b.SatisTarihi.Date)
            .Select(g => new { Gun = g.Key, Adet = g.Count(), Ciro = g.Sum(b => b.Ucret) })
            .ToDictionaryAsync(g => DateOnly.FromDateTime(g.Gun));

        // Satış olmayan günler de grafikte 0 olarak görünsün
        return Enumerable.Range(0, bitis.DayNumber - baslangic.DayNumber + 1)
            .Select(baslangic.AddDays)
            .Select(gun => satisOlanGunler.TryGetValue(gun, out var satis)
                ? new GunlukSatisSatiri(gun, satis.Adet, satis.Ciro)
                : new GunlukSatisSatiri(gun, 0, 0m))
            .ToList();
    }

    private static async Task<List<GuzergahSatisSatiri>> GuzergahlarAsync(IQueryable<Bilet> satislar)
    {
        var satirlar = await satislar
            .GroupBy(b => new { Kalkis = b.Sefer!.KalkisSehir!.Ad, Varis = b.Sefer.VarisSehir!.Ad })
            .Select(g => new { g.Key.Kalkis, g.Key.Varis, Adet = g.Count(), Ciro = g.Sum(b => b.Ucret) })
            .OrderByDescending(g => g.Adet).ThenByDescending(g => g.Ciro).ThenBy(g => g.Kalkis)
            .Take(EnFazlaGuzergah)
            .ToListAsync();

        return satirlar.Select(g => new GuzergahSatisSatiri(g.Kalkis, g.Varis, g.Adet, g.Ciro)).ToList();
    }

    // Kalkışı aralıkta olan ve iptal edilmemiş seferlerin satılan koltuk / toplam koltuk oranı
    private async Task<List<FirmaDolulukSatiri>> FirmaDoluluklariAsync(DateTime ilkAn, DateTime sonAn)
    {
        var seferler = await _context.Seferler
            .AsNoTracking()
            .Where(s => s.KalkisZamani >= ilkAn && s.KalkisZamani < sonAn && s.Durum != SeferDurumu.Iptal)
            .Select(s => new
            {
                Firma = s.Firma!.Ad,
                Koltuk = s.Otobus!.KoltukSayisi ?? 0,
                Dolu = s.Biletler.Count(b => b.Durum == BiletDurumu.Aktif)
            })
            .GroupBy(s => s.Firma)
            .Select(g => new { Firma = g.Key, Sefer = g.Count(), Koltuk = g.Sum(s => s.Koltuk), Dolu = g.Sum(s => s.Dolu) })
            .ToListAsync();

        return seferler
            .Select(f => new FirmaDolulukSatiri(f.Firma, f.Sefer, f.Koltuk, f.Dolu))
            .OrderByDescending(f => f.Yuzde).ThenBy(f => f.FirmaAdi)
            .ToList();
    }
}
