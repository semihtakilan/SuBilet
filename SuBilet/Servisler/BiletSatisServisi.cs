using Microsoft.EntityFrameworkCore;
using Npgsql;
using SuBilet.Data;
using SuBilet.Models;
using SuBilet.Models.ViewModels;

namespace SuBilet.Servisler;

public record SatisSonucu(Odeme? Odeme, string? Hata)
{
    public bool Basarili => Odeme != null;
}

// Ödeme ve bilet kayıtları tek bir transaction içinde oluşturulur: biri kaydedilemezse hiçbiri kaydedilmez.
// Aynı koltuğun iki kez satılması iki katmanda engellenir:
//   1. Satış sırasında seferin satırı kilitlenir (SELECT ... FOR UPDATE). Aynı sefere aynı anda gelen
//      ikinci satış, birincisi bitene kadar bekler; sonra koltukları yeniden kontrol edince dolu görür.
//   2. Biletler tablosundaki (SeferId, KoltukNo) benzersiz indeksi son güvencedir; kilidi atlayan bir
//      kayıt olursa veritabanı reddeder ve kullanıcıya "koltuk doldu" mesajı gösterilir.
public class BiletSatisServisi
{
    private const string KoltukIndeksi = "IX_Biletler_SeferId_KoltukNo";
    private const string PnrIndeksi = "IX_Biletler_PnrKodu";
    private const int EnFazlaDeneme = 3;

    private readonly AppDbContext _context;
    private readonly KoltukDurumServisi _koltukDurumServisi;
    private readonly ILogger<BiletSatisServisi> _gunluk;

    public BiletSatisServisi(
        AppDbContext context, KoltukDurumServisi koltukDurumServisi, ILogger<BiletSatisServisi> gunluk)
    {
        _context = context;
        _koltukDurumServisi = koltukDurumServisi;
        _gunluk = gunluk;
    }

    // Kart bilgilerinden yalnızca son 4 hane gelir ve saklanır
    public async Task<SatisSonucu> SatinAlAsync(
        string kullaniciId, int seferId, IReadOnlyList<YolcuBilgisiItemViewModel> yolcular, string kartSonDortHane)
    {
        for (var deneme = 1; ; deneme++)
        {
            _context.ChangeTracker.Clear();
            await using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                var sonuc = await KaydetAsync(kullaniciId, seferId, yolcular, kartSonDortHane);
                if (sonuc.Basarili)
                {
                    await transaction.CommitAsync();
                    _gunluk.LogInformation(
                        "Bilet satıldı: ödeme {OdemeId}, sefer {SeferId}, koltuk {Koltuklar}, {Tutar} TL, kullanıcı {KullaniciId}",
                        sonuc.Odeme!.Id, seferId, string.Join(",", yolcular.Select(y => y.KoltukNo)),
                        sonuc.Odeme.ToplamTutar, kullaniciId);
                }
                else
                {
                    _gunluk.LogWarning("Satış yapılmadı: sefer {SeferId}, kullanıcı {KullaniciId}: {Sebep}",
                        seferId, kullaniciId, sonuc.Hata);
                }

                // Başarısızsa transaction commit edilmeden kapanır, yani geri alınır
                return sonuc;
            }
            catch (DbUpdateException ex) when (BenzersizlikIhlali(ex) == KoltukIndeksi)
            {
                // Aynı koltuk aynı anda iki kez satılmaya çalışıldı; indeks ikincisini durdurdu
                _gunluk.LogWarning("Eşzamanlı satışta koltuk çakıştı: sefer {SeferId}, kullanıcı {KullaniciId}",
                    seferId, kullaniciId);
                return new SatisSonucu(null, "Seçtiğiniz koltuklardan biri az önce satıldı. Lütfen başka bir koltuk seçin.");
            }
            catch (DbUpdateException ex) when (BenzersizlikIhlali(ex) == PnrIndeksi && deneme < EnFazlaDeneme)
            {
                // Aynı anda başka bir satış aynı PNR'ı aldı (çok nadir); yeni PNR'larla baştan denenir
            }
        }
    }

    private async Task<SatisSonucu> KaydetAsync(
        string kullaniciId, int seferId, IReadOnlyList<YolcuBilgisiItemViewModel> yolcular, string kartSonDortHane)
    {
        // Seferin satırını transaction bitene kadar kilitler; aynı seferin satışları sıraya girer
        await _context.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM \"Seferler\" WHERE \"Id\" = {seferId} FOR UPDATE");

        // Kilit alındıktan sonra sefer ve koltuklar yeniden okunur: bekleme sırasında satılan koltuklar da görünür
        var sefer = await _context.Seferler.AsNoTracking().FirstOrDefaultAsync(s => s.Id == seferId);
        if (sefer == null || sefer.Durum != SeferDurumu.Aktif || sefer.KalkisZamani <= DateTime.Now)
        {
            return new SatisSonucu(null, "Bu sefer için bilet satışı yapılmıyor.");
        }

        var (koltuklarUygun, hataMesaji) = await _koltukDurumServisi.SecimiDogrulaAsync(
            seferId, yolcular.Select(y => (y.KoltukNo, y.Cinsiyet)).ToList());
        if (!koltuklarUygun)
        {
            return new SatisSonucu(null, hataMesaji);
        }

        // Yolcu bilgileri adımındaki kural ödeme anında da geçerli: bir T.C. kimlik no ile
        // bir seferde tek aktif bilet olur (bu arada başka bir satın almada kullanılmış olabilir)
        var tcler = yolcular.Select(y => y.TcKimlikNo).ToList();
        if (await _context.Biletler.AnyAsync(b =>
                b.SeferId == seferId && b.Durum == BiletDurumu.Aktif && tcler.Contains(b.TcKimlikNo)))
        {
            return new SatisSonucu(null, "Yolculardan birinin T.C. kimlik numarasıyla bu seferde zaten aktif bir bilet bulunuyor.");
        }

        var simdi = DateTime.Now;
        var fiyat = sefer.Fiyat ?? 0m;
        var pnrler = await PnrUretici.BenzersizUretAsync(_context, yolcular.Count);

        var odeme = new Odeme
        {
            KullaniciId = kullaniciId,
            ToplamTutar = fiyat * yolcular.Count,
            KartSonDortHane = kartSonDortHane,
            OdemeTarihi = simdi,
            Durum = OdemeDurumu.Basarili,
            Biletler = yolcular
                .Select((y, i) => new Bilet
                {
                    PnrKodu = pnrler[i],
                    SeferId = seferId,
                    KullaniciId = kullaniciId,
                    KoltukNo = y.KoltukNo,
                    YolcuAd = y.YolcuAd.Trim(),
                    YolcuSoyad = y.YolcuSoyad.Trim(),
                    TcKimlikNo = y.TcKimlikNo,
                    Cinsiyet = y.Cinsiyet,
                    Ucret = fiyat,
                    Durum = BiletDurumu.Aktif,
                    SatisTarihi = simdi
                })
                .ToList()
        };

        // Ödeme ve biletleri tek SaveChanges ile, transaction içinde yazılır
        _context.Odemeler.Add(odeme);
        await _context.SaveChangesAsync();
        return new SatisSonucu(odeme, null);
    }

    // Benzersiz indeks ihlaliyse indeksin adını, değilse null döndürür
    private static string? BenzersizlikIhlali(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg
            ? pg.ConstraintName
            : null;
}
