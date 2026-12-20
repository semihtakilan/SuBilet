using Microsoft.EntityFrameworkCore;
using SuBilet.Data;
using SuBilet.Models;

namespace SuBilet.Servisler;

// Bilet iptali. Bilet tek tek iptal edilir:
//   - Biletin durumu İptal olur. Koltuk böylece yeniden satışa açılır: dolu koltuk sorguları ve
//     (SeferId, KoltukNo) benzersiz indeksi yalnızca aktif biletleri sayar.
//   - Ödemedeki biletlerin hepsi iptal edilince ödeme İade durumuna alınır. Kısmi iptalde ödeme
//     Başarılı kalır; iade edilen tutar iptal edilen biletlerin ücretidir.
//   - Sefer iptal edilince (yönetim paneli, firma paneli, API) aktif biletlerinin hepsi aynı kuralla
//     iptal edilir; süre sınırı yoktur, çünkü iptal eden yolcu değil firmadır.
// Web sitesi ve ileride mobil API aynı kuralı kullansın diye iş burada, controller'da değil.
public class BiletIptalServisi
{
    // Kalkışa bu süreden az kalan bilet iptal edilemez
    public static readonly TimeSpan EnGecIptalSuresi = TimeSpan.FromHours(1);

    private readonly AppDbContext _context;
    private readonly ILogger<BiletIptalServisi> _gunluk;

    public BiletIptalServisi(AppDbContext context, ILogger<BiletIptalServisi> gunluk)
    {
        _context = context;
        _gunluk = gunluk;
    }

    public static bool IptalEdilebilir(BiletDurumu durum, SeferDurumu seferDurumu, DateTime kalkisZamani, DateTime simdi) =>
        durum == BiletDurumu.Aktif &&
        seferDurumu == SeferDurumu.Aktif &&
        kalkisZamani - simdi >= EnGecIptalSuresi;

    public async Task<(bool Basarili, string Mesaj)> IptalEtAsync(string kullaniciId, int biletId)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();

        // Ödemenin satırı kilitlenir: aynı ödemenin iki bileti aynı anda iptal edilirse
        // ikisi de "diğeri hâlâ aktif" sanıp ödemeyi Başarılı bırakmasın
        var odemeId = await _context.Biletler
            .Where(b => b.Id == biletId && b.KullaniciId == kullaniciId)
            .Select(b => (int?)b.OdemeId)
            .FirstOrDefaultAsync();
        if (odemeId == null)
        {
            return (false, "Bilet bulunamadı.");
        }

        await _context.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM \"Odemeler\" WHERE \"Id\" = {odemeId} FOR UPDATE");

        var bilet = await _context.Biletler
            .Include(b => b.Sefer)
            .Include(b => b.Odeme!).ThenInclude(o => o.Biletler)
            .FirstAsync(b => b.Id == biletId);

        if (bilet.Durum == BiletDurumu.Iptal)
        {
            return (false, "Bu bilet zaten iptal edilmiş.");
        }

        var kalkis = bilet.Sefer?.KalkisZamani ?? DateTime.MinValue;
        if (!IptalEdilebilir(bilet.Durum, bilet.Sefer?.Durum ?? SeferDurumu.Iptal, kalkis, DateTime.Now))
        {
            return (false, $"Kalkışa {EnGecIptalSuresi.TotalHours:0} saatten az kalan ya da kalkmış seferin bileti iptal edilemez.");
        }

        bilet.Durum = BiletDurumu.Iptal;
        if (bilet.Odeme!.Biletler.All(b => b.Durum == BiletDurumu.Iptal))
        {
            bilet.Odeme.Durum = OdemeDurumu.Iade;
        }

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        _gunluk.LogInformation(
            "Bilet iptal edildi: bilet {BiletId} ({Pnr}), sefer {SeferId}, {Ucret} TL iade, ödeme {OdemeId} {OdemeDurumu}, kullanıcı {KullaniciId}",
            bilet.Id, bilet.PnrKodu, bilet.SeferId, bilet.Ucret, bilet.OdemeId, bilet.Odeme.Durum, kullaniciId);

        return (true, $"{bilet.PnrKodu} PNR kodlu bilet iptal edildi. {bilet.Ucret:C2} kartınıza (**** {bilet.Odeme.KartSonDortHane}) iade edilecek.");
    }

    // Sefer iptal edilirken çağrılır: seferin aktif biletleri iptal edilir, biletlerinin hepsi iptal olan
    // ödemeler İade'ye alınır. Değişiklikler kaydedilmez; seferin yeni durumuyla aynı SaveChanges'ta yazılsın
    // diye çağıran taraf transaction açar ve kaydeder. Seferin satırı kilitlenir: bu sırada aynı sefere
    // satış yapılamaz (BiletSatisServisi de aynı satırı kilitler).
    public async Task<int> SeferinBiletleriniIptalEtAsync(int seferId)
    {
        if (_context.Database.CurrentTransaction == null)
        {
            throw new InvalidOperationException("Sefer iptali bir transaction içinde yapılmalı.");
        }

        await _context.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM \"Seferler\" WHERE \"Id\" = {seferId} FOR UPDATE");

        var biletler = await _context.Biletler
            .Include(b => b.Odeme!).ThenInclude(o => o.Biletler)
            .Where(b => b.SeferId == seferId && b.Durum == BiletDurumu.Aktif)
            .ToListAsync();

        foreach (var bilet in biletler)
        {
            bilet.Durum = BiletDurumu.Iptal;
        }

        var iadeEdilenOdeme = 0;
        foreach (var odeme in biletler.Select(b => b.Odeme!).Distinct())
        {
            if (odeme.Biletler.All(b => b.Durum == BiletDurumu.Iptal))
            {
                odeme.Durum = OdemeDurumu.Iade;
                iadeEdilenOdeme++;
            }
        }

        if (biletler.Count > 0)
        {
            _gunluk.LogInformation(
                "Sefer {SeferId} iptal edildi: {BiletSayisi} bilet iptal, {OdemeSayisi} ödeme iade, toplam {Tutar} TL",
                seferId, biletler.Count, iadeEdilenOdeme, biletler.Sum(b => b.Ucret));
        }

        return biletler.Count;
    }
}
