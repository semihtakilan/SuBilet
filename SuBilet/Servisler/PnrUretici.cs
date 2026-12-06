using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using SuBilet.Data;

namespace SuBilet.Servisler;

// Her biletin kendi PNR kodu vardır (veritabanında benzersiz indeks, en fazla 8 karakter).
// Karışmasın diye 0/O ve 1/I gibi benzeyen karakterler ile Türk alfabesinde olmayan
// Q, W, X kullanılmaz. Mobil uygulamadaki PnrUretici de aynı kuralları kullanır.
public static class PnrUretici
{
    public const int Uzunluk = 6;
    private const string Karakterler = "ABCDEFGHJKLMNPRSTUVYZ23456789";

    public static string Uret() =>
        new(RandomNumberGenerator.GetItems<char>(Karakterler, Uzunluk));

    // İstenen sayıda, hem kendi aralarında hem veritabanındaki biletlerden farklı PNR üretir.
    // 29^6 ≈ 600 milyon olasılık olduğu için çakışma çok nadirdir; olursa yalnızca çakışan yeniden üretilir.
    public static async Task<List<string>> BenzersizUretAsync(AppDbContext context, int adet)
    {
        var pnrler = new HashSet<string>();
        while (pnrler.Count < adet)
        {
            var adaylar = Enumerable.Range(0, adet - pnrler.Count)
                .Select(_ => Uret())
                .Where(p => !pnrler.Contains(p))
                .Distinct()
                .ToList();

            var kullanilanlar = await context.Biletler
                .Where(b => adaylar.Contains(b.PnrKodu))
                .Select(b => b.PnrKodu)
                .ToListAsync();

            pnrler.UnionWith(adaylar.Except(kullanilanlar));
        }

        return pnrler.ToList();
    }
}
