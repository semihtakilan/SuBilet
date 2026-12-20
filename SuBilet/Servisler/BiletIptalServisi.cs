using Microsoft.EntityFrameworkCore;
using SuBilet.Data;
using SuBilet.Models;

namespace SuBilet.Servisler;

// Bilet iptali. Bilet tek tek iptal edilir:
//   - Biletin durumu İptal olur. Koltuk böylece yeniden satışa açılır: dolu koltuk sorguları ve
//     (SeferId, KoltukNo) benzersiz indeksi yalnızca aktif biletleri sayar.
//   - Ödemedeki biletlerin hepsi iptal edilince ödeme İade durumuna alınır. Kısmi iptalde ödeme
//     Başarılı kalır; iade edilen tutar iptal edilen biletlerin ücretidir.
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
}
