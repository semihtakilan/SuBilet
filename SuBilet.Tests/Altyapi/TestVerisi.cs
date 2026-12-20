using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using SuBilet.DTOs;
using SuBilet.Models;

namespace SuBilet.Tests.Altyapi;

// Senaryoların ortak hazırlıkları: sefer ekleme, yolcu kaydı, token, geçerli T.C. kimlik no.
public static class TestVerisi
{
    public const int Istanbul = 34;
    public const int Ankara = 6;
    public const int AnadoluEkspres = 1;
    public const int EgeYildizi = 2;

    private static int _sayac = 1000;

    // Her çağrı yeni bir otobüs ve sefer ekler; testler birbirinin koltuklarına dokunmaz.
    // Otobüs 2+1 düzende: 1 tekli, 2 ile 3 yan yana koltuktur (KoltukPlani).
    public static async Task<Sefer> SeferEkleAsync(
        SuBiletFabrikasi fabrika, TimeSpan kalkisaKalan, int firmaId = AnadoluEkspres,
        int kalkisSehirId = Istanbul, int varisSehirId = Ankara, decimal fiyat = 650m)
    {
        var kalkis = DateTime.Now.Add(kalkisaKalan);
        kalkis = new DateTime(kalkis.Year, kalkis.Month, kalkis.Day, kalkis.Hour, kalkis.Minute, 0);

        var sefer = new Sefer
        {
            FirmaId = firmaId,
            Otobus = new Otobus
            {
                FirmaId = firmaId,
                Plaka = $"34 TST {Interlocked.Increment(ref _sayac)}",
                KoltukDuzeni = KoltukDuzeni.IkiArtiBir,
                KoltukSayisi = 39,
                Ozellikler = ["Wi-Fi", "Priz"]
            },
            KalkisSehirId = kalkisSehirId,
            VarisSehirId = varisSehirId,
            KalkisZamani = kalkis,
            TahminiVarisZamani = kalkis.AddHours(6),
            Fiyat = fiyat,
            Durum = SeferDurumu.Aktif
        };

        await using var db = fabrika.YeniBaglam();
        db.Seferler.Add(sefer);
        await db.SaveChangesAsync();
        return sefer;
    }

    public static string YeniEposta(string onEk = "yolcu") =>
        $"{onEk}.{Guid.NewGuid().ToString("N")[..10]}@example.com";

    // POST /api/hesap/kayit; token isteğe bağlı olarak istemcinin başlığına yazılır
    public static async Task<TokenYanitiDto> YolcuKaydetAsync(HttpClient istemci, string soyad = "Yılmaz")
    {
        var cevap = await istemci.PostAsJsonAsync("/api/hesap/kayit", new KayitDto
        {
            Ad = "Deneme",
            Soyad = soyad,
            Eposta = YeniEposta(),
            Telefon = "0532 123 45 67",
            Sifre = "Deneme.2026"
        });
        Assert.Equal(HttpStatusCode.Created, cevap.StatusCode);
        return (await cevap.Content.ReadFromJsonAsync<TokenYanitiDto>())!;
    }

    public static async Task<string> TokenAlAsync(HttpClient istemci, string eposta, string sifre)
    {
        var cevap = await istemci.PostAsJsonAsync("/api/hesap/giris", new GirisDto { Eposta = eposta, Sifre = sifre });
        Assert.Equal(HttpStatusCode.OK, cevap.StatusCode);
        return (await cevap.Content.ReadFromJsonAsync<TokenYanitiDto>())!.Token;
    }

    public static Task<string> YoneticiTokeniAsync(HttpClient istemci) =>
        TokenAlAsync(istemci, SuBiletFabrikasi.YoneticiEposta, SuBiletFabrikasi.YoneticiSifre);

    public static HttpClient TokenIle(this HttpClient istemci, string token)
    {
        istemci.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return istemci;
    }

    public static YolcuIstegiDto Yolcu(int koltukNo, Cinsiyet cinsiyet, string soyad = "Yılmaz") => new()
    {
        KoltukNo = koltukNo,
        Cinsiyet = (int)cinsiyet,
        YolcuAd = cinsiyet == Cinsiyet.Kadin ? "Ayşe" : "Mehmet",
        YolcuSoyad = soyad,
        TcKimlikNo = TcUret()
    };

    // Kural: ilk hane 0 değil; 10. hane = ((1,3,5,7,9. haneler) * 7 - (2,4,6,8. haneler)) mod 10;
    // 11. hane = ilk 10 hanenin toplamı mod 10 (web'deki TcKimlikNoAttribute ile aynı)
    public static string TcUret()
    {
        var h = new int[11];
        h[0] = Random.Shared.Next(1, 10);
        for (var i = 1; i < 9; i++) h[i] = Random.Shared.Next(0, 10);
        h[9] = (((h[0] + h[2] + h[4] + h[6] + h[8]) * 7 - (h[1] + h[3] + h[5] + h[7])) % 10 + 10) % 10;
        h[10] = h.Take(10).Sum() % 10;
        return string.Concat(h);
    }
}
