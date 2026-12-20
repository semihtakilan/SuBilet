using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SuBilet.Dogrulama;
using SuBilet.Models;
using SuBilet.Servisler;

namespace SuBilet.Data;

// Geliştirme ortamında boş veritabanını denenebilir hale getirir (README > Örnek veri ve hesaplar):
//   - örnek hesaplar: yolcu ve Anadolu Ekspres'in firma yetkilisi (şifre: OrnekSifre)
//   - her firmaya 3 otobüs; 15 güzergâhta geçmiş 10 gün ve gelecek 14 gün için günde 1-3 sefer
//   - geçmiş ve yaklaşan seferlere satılmış biletler; satış raporu ve popüler güzergâhlar dolu görünür
// Yalnızca hiç otobüs yokken çalışır; elle girilmiş verinin üstüne yazmaz. Tarihler çalıştırıldığı güne
// göre üretilir. Yeniden üretmek için: dotnet ef database drop, dotnet ef database update, dotnet run.
public static class OrnekVeri
{
    public const string OrnekSifre = "Ornek.2026";
    public const string YolcuEposta = "yolcu@subilet.com";
    public const string FirmaYetkilisiEposta = "firma@subilet.com";

    private const int GecmisGun = 10;
    private const int GelecekGun = 14;

    // Kalkış, varış (şehir Id = plaka), süre, taban fiyat, seferi yapan firmalar, kalkış saatleri
    private record Guzergah(int Kalkis, int Varis, double Saat, decimal Fiyat, int[] Firmalar, string[] Kalkislar);

    private static readonly Guzergah[] Guzergahlar =
    [
        new(34, 6, 6, 650, [1, 3], ["08:00", "13:30", "23:00"]),
        new(6, 34, 6, 650, [3, 1], ["09:00", "15:00", "23:30"]),
        new(34, 35, 8, 800, [2, 3], ["10:00", "22:00"]),
        new(35, 34, 8, 800, [3, 2], ["09:30", "22:30"]),
        new(6, 35, 8, 750, [1, 2], ["08:30", "21:30"]),
        new(35, 6, 8, 750, [2, 1], ["09:00", "22:00"]),
        new(34, 7, 11, 950, [3, 2], ["19:00", "21:00"]),
        new(7, 34, 11, 950, [2, 3], ["18:30", "20:30"]),
        new(6, 7, 8, 800, [1], ["10:00", "22:30"]),
        new(34, 61, 15, 1100, [4], ["17:00"]),
        new(61, 34, 15, 1100, [4], ["16:00"]),
        new(34, 50, 10, 900, [5], ["21:00"]),
        new(50, 34, 10, 900, [5], ["20:00"]),
        new(6, 50, 4.5, 450, [5, 1], ["08:00", "16:30"]),
        new(34, 16, 2.5, 350, [3], ["08:00", "18:00"])
    ];

    // Firma başına otobüsler: plaka, düzen, koltuk sayısı, özellikler
    private static readonly Dictionary<int, (string Plaka, KoltukDuzeni Duzen, int Koltuk, string[] Ozellikler)[]> Otobusler = new()
    {
        [1] = [("06 AE 101", KoltukDuzeni.IkiArtiBir, 39, ["Wi-Fi", "Priz", "Koltuk ekranı", "İkram"]),
               ("06 AE 102", KoltukDuzeni.IkiArtiIki, 46, ["Wi-Fi", "Klima"]),
               ("06 AE 103", KoltukDuzeni.IkiArtiBir, 36, ["Wi-Fi", "USB", "İkram", "Klima"])],
        [2] = [("35 EY 201", KoltukDuzeni.IkiArtiBir, 39, ["Wi-Fi", "Priz", "İkram"]),
               ("35 EY 202", KoltukDuzeni.IkiArtiIki, 50, ["Klima", "USB"]),
               ("35 EY 203", KoltukDuzeni.IkiArtiBir, 33, ["Wi-Fi", "Priz", "Koltuk ekranı"])],
        [3] = [("34 BS 301", KoltukDuzeni.IkiArtiBir, 39, ["Wi-Fi", "Priz", "Koltuk ekranı", "İkram", "Klima"]),
               ("34 BS 302", KoltukDuzeni.IkiArtiIki, 46, ["Wi-Fi", "Klima"]),
               ("34 BS 303", KoltukDuzeni.IkiArtiIki, 42, ["USB", "Klima"])],
        [4] = [("61 KH 401", KoltukDuzeni.IkiArtiBir, 39, ["Wi-Fi", "Priz", "İkram"]),
               ("61 KH 402", KoltukDuzeni.IkiArtiIki, 46, ["Klima"]),
               ("61 KH 403", KoltukDuzeni.IkiArtiBir, 36, ["Wi-Fi", "USB", "Koltuk ekranı"])],
        [5] = [("50 KY 501", KoltukDuzeni.IkiArtiBir, 39, ["Wi-Fi", "Priz", "İkram", "Klima"]),
               ("50 KY 502", KoltukDuzeni.IkiArtiIki, 46, ["Wi-Fi", "Klima"]),
               ("50 KY 503", KoltukDuzeni.IkiArtiBir, 33, ["Priz", "USB"])]
    };

    private static readonly string[] ErkekAdlari = ["Ahmet", "Mehmet", "Mustafa", "Ali", "Emre", "Burak", "Can", "Murat", "Oğuz", "Kerem", "Hakan", "Serkan", "Yusuf", "İbrahim", "Çağrı"];
    private static readonly string[] KadinAdlari = ["Ayşe", "Fatma", "Zeynep", "Elif", "Merve", "Esra", "Selin", "Büşra", "Gül", "Derya", "Özge", "İrem", "Şule", "Ebru", "Nur"];
    private static readonly string[] Soyadlar = ["Yılmaz", "Kaya", "Demir", "Şahin", "Çelik", "Yıldız", "Yıldırım", "Öztürk", "Aydın", "Özdemir", "Arslan", "Doğan", "Kılıç", "Aslan", "Çetin", "Koç", "Kurt", "Özkan", "Şimşek", "Polat"];

    public static async Task TohumlaAsync(IServiceProvider servisler)
    {
        using var kapsam = servisler.CreateScope();
        var db = kapsam.ServiceProvider.GetRequiredService<AppDbContext>();
        var kullanicilar = kapsam.ServiceProvider.GetRequiredService<UserManager<Kullanici>>();
        var gunluk = kapsam.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("OrnekVeri");

        if (await db.Otobusler.AnyAsync())
        {
            return;
        }

        // Aynı gün çalıştırılınca aynı veri çıksın
        var rastgele = new Random(2026);
        var simdi = DateTime.Now;

        // Hesaplar
        var yolcu = await HesapAsync(kullanicilar, YolcuEposta, "Elif", "Yıldız", "05321234567", Roller.Yolcu);
        var yetkili = await HesapAsync(kullanicilar, FirmaYetkilisiEposta, "Murat", "Kaya", "05337654321", Roller.FirmaYetkilisi);
        yetkili.FirmaId = 1;
        await kullanicilar.UpdateAsync(yetkili);

        // Raporda satışlar tek kişide toplanmasın diye adı geçmeyen birkaç yolcu daha
        var alicilar = new List<Kullanici>();
        for (var i = 1; i <= 6; i++)
        {
            var ad = i % 2 == 0 ? KadinAdlari[i] : ErkekAdlari[i];
            alicilar.Add(await HesapAsync(kullanicilar, $"ornek.yolcu{i}@subilet.example", ad, Soyadlar[i],
                $"0535{rastgele.Next(1000000, 9999999)}", Roller.Yolcu));
        }

        // Otobüsler
        var otobusler = Otobusler.ToDictionary(
            f => f.Key,
            f => f.Value.Select(o => new Otobus
            {
                FirmaId = f.Key,
                Plaka = o.Plaka,
                KoltukDuzeni = o.Duzen,
                KoltukSayisi = o.Koltuk,
                Ozellikler = o.Ozellikler.ToList()
            }).ToList());
        db.Otobusler.AddRange(otobusler.Values.SelectMany(o => o));

        // Seferler: firmalar ve otobüsleri sırayla dağıtılır; gece seferleri %10 ucuz
        var seferler = new List<Sefer>();
        var sira = 0;
        for (var gun = -GecmisGun; gun < GelecekGun; gun++)
        {
            var tarih = DateTime.Today.AddDays(gun);
            foreach (var g in Guzergahlar)
            {
                for (var k = 0; k < g.Kalkislar.Length; k++)
                {
                    var firmaId = g.Firmalar[k % g.Firmalar.Length];
                    var otobus = otobusler[firmaId][sira++ % 3];
                    var kalkis = tarih.Add(TimeSpan.Parse(g.Kalkislar[k]));
                    var fiyat = g.Fiyat * (1 + (firmaId - 3) * 0.03m) * (kalkis.Hour >= 21 ? 0.9m : 1m);

                    seferler.Add(new Sefer
                    {
                        FirmaId = firmaId,
                        Otobus = otobus,
                        KalkisSehirId = g.Kalkis,
                        VarisSehirId = g.Varis,
                        KalkisZamani = kalkis,
                        TahminiVarisZamani = kalkis.AddHours(g.Saat),
                        Fiyat = Math.Round(fiyat / 10) * 10,
                        Durum = kalkis < simdi ? SeferDurumu.Tamamlandi : SeferDurumu.Aktif
                    });
                }
            }
        }
        db.Seferler.AddRange(seferler);

        // Biletler: geçmiş seferler %40-85, yaklaşanlar kalkışa yaklaştıkça daha dolu
        var pnrler = new HashSet<string>();
        var biletSayisi = 0;
        foreach (var sefer in seferler)
        {
            var kalanGun = (sefer.KalkisZamani!.Value - simdi).TotalDays;
            var oran = kalanGun < 0 ? 0.40 + rastgele.NextDouble() * 0.45
                : Math.Max(0, 0.55 - kalanGun * 0.04) * rastgele.NextDouble();
            var otobus = sefer.Otobus!;
            var koltuklar = KoltuklariDoldur(otobus, (int)(otobus.KoltukSayisi!.Value * oran), rastgele);

            // Koltuklar 1-3 kişilik satın almalara bölünür
            for (var i = 0; i < koltuklar.Count;)
            {
                var kisi = Math.Min(rastgele.Next(1, 4), koltuklar.Count - i);
                var alici = alicilar[rastgele.Next(alicilar.Count)];
                var satis = SatisZamani(sefer.KalkisZamani.Value, simdi, rastgele);
                db.Odemeler.Add(SatinAlma(alici, sefer, koltuklar.GetRange(i, kisi), satis, iptal: rastgele.Next(20) == 0, rastgele, pnrler));
                biletSayisi += kisi;
                i += kisi;
            }
        }

        // Örnek yolcunun Biletlerim sayfası: yarın ve 5 gün sonra aktif, 3 gün önce tamamlanmış, bir de iptal edilmiş bilet
        (int Gun, int Kalkis, int Varis, bool Iptal)[] yolcununBiletleri = [(1, 34, 6, false), (5, 6, 35, false), (-3, 35, 34, false), (8, 34, 7, true)];
        foreach (var (gun, kalkis, varis, iptal) in yolcununBiletleri)
        {
            var sefer = seferler.First(s => s.KalkisSehirId == kalkis && s.VarisSehirId == varis &&
                                            s.KalkisZamani!.Value.Date == DateTime.Today.AddDays(gun));
            var koltuk = BosTekKoltuk(sefer, db);
            var satis = SatisZamani(sefer.KalkisZamani!.Value, simdi, rastgele);
            db.Odemeler.Add(SatinAlma(yolcu, sefer, [(koltuk, Cinsiyet.Kadin)], satis, iptal, rastgele, pnrler,
                yolcuAdi: ("Elif", "Yıldız")));
            biletSayisi++;
        }

        await db.SaveChangesAsync();
        gunluk.LogInformation("Örnek veri eklendi: {Otobus} otobüs, {Sefer} sefer, {Bilet} bilet, {Hesap} hesap",
            otobusler.Values.Sum(o => o.Count), seferler.Count, biletSayisi, alicilar.Count + 2);
    }

    private static async Task<Kullanici> HesapAsync(UserManager<Kullanici> kullanicilar, string eposta,
        string ad, string soyad, string telefon, string rol)
    {
        var kullanici = await kullanicilar.FindByEmailAsync(eposta);
        if (kullanici == null)
        {
            kullanici = new Kullanici
            {
                UserName = eposta,
                Email = eposta,
                EmailConfirmed = true,
                PhoneNumber = telefon,
                Ad = ad,
                Soyad = soyad
            };
            var sonuc = await kullanicilar.CreateAsync(kullanici, OrnekSifre);
            if (!sonuc.Succeeded)
            {
                throw new InvalidOperationException($"Örnek hesap oluşturulamadı ({eposta}): " +
                                                    string.Join(" ", sonuc.Errors.Select(h => h.Description)));
            }
        }

        if (!await kullanicilar.IsInRoleAsync(kullanici, rol))
        {
            await kullanicilar.AddToRoleAsync(kullanici, rol);
        }
        return kullanici;
    }

    // Rastgele koltuklar; yanı dolu koltuğa aynı cinsiyetten yolcu oturur (yan koltuk kuralı)
    private static List<(int KoltukNo, Cinsiyet Cinsiyet)> KoltuklariDoldur(Otobus otobus, int adet, Random rastgele)
    {
        var duzen = otobus.KoltukDuzeni!.Value;
        var koltukSayisi = otobus.KoltukSayisi!.Value;
        var dolu = new Dictionary<int, Cinsiyet>();

        foreach (var no in Enumerable.Range(1, koltukSayisi).OrderBy(_ => rastgele.Next()).Take(adet))
        {
            var yan = KoltukPlani.YanKoltuk(no, duzen, koltukSayisi);
            dolu[no] = yan.HasValue && dolu.TryGetValue(yan.Value, out var yanCinsiyet)
                ? yanCinsiyet
                : rastgele.Next(2) == 0 ? Cinsiyet.Erkek : Cinsiyet.Kadin;
        }

        return dolu.Select(d => (d.Key, d.Value)).ToList();
    }

    // Örnek yolcuya, yanında kimse oturmayan ya da yanı kadın olan boş bir koltuk
    private static int BosTekKoltuk(Sefer sefer, AppDbContext db)
    {
        var dolu = db.ChangeTracker.Entries<Bilet>()
            .Select(e => e.Entity)
            .Where(b => b.Sefer == sefer)
            .ToDictionary(b => b.KoltukNo, b => b.Cinsiyet);
        var duzen = sefer.Otobus!.KoltukDuzeni!.Value;
        var koltukSayisi = sefer.Otobus.KoltukSayisi!.Value;

        return Enumerable.Range(1, koltukSayisi).First(no =>
            !dolu.ContainsKey(no) &&
            (KoltukPlani.YanKoltuk(no, duzen, koltukSayisi) is not { } yan ||
             !dolu.TryGetValue(yan, out var c) || c == Cinsiyet.Kadin));
    }

    // Kalkıştan en fazla 10 gün önce, en geç kalkıştan 1 saat önce ya da şimdi
    private static DateTime SatisZamani(DateTime kalkis, DateTime simdi, Random rastgele)
    {
        var enGec = kalkis.AddHours(-1) < simdi ? kalkis.AddHours(-1) : simdi;
        var enErken = kalkis.AddDays(-10);
        if (enErken >= enGec)
        {
            enErken = enGec.AddHours(-12);
        }
        var zaman = enErken.AddMinutes(rastgele.NextDouble() * (enGec - enErken).TotalMinutes);
        return new DateTime(zaman.Year, zaman.Month, zaman.Day, zaman.Hour, zaman.Minute, zaman.Second);
    }

    private static Odeme SatinAlma(Kullanici alici, Sefer sefer, List<(int KoltukNo, Cinsiyet Cinsiyet)> koltuklar,
        DateTime satis, bool iptal, Random rastgele, HashSet<string> pnrler, (string Ad, string Soyad)? yolcuAdi = null)
    {
        var soyad = Soyadlar[rastgele.Next(Soyadlar.Length)];
        return new Odeme
        {
            KullaniciId = alici.Id,
            ToplamTutar = sefer.Fiyat!.Value * koltuklar.Count,
            KartSonDortHane = rastgele.Next(1000, 10000).ToString(),
            OdemeTarihi = satis,
            Durum = iptal ? OdemeDurumu.Iade : OdemeDurumu.Basarili,
            Biletler = koltuklar.Select(k => new Bilet
            {
                PnrKodu = YeniPnr(pnrler),
                Sefer = sefer,
                KullaniciId = alici.Id,
                KoltukNo = k.KoltukNo,
                YolcuAd = yolcuAdi?.Ad ?? (k.Cinsiyet == Cinsiyet.Kadin ? KadinAdlari : ErkekAdlari)[rastgele.Next(15)],
                YolcuSoyad = yolcuAdi?.Soyad ?? soyad,
                TcKimlikNo = TcUret(rastgele),
                Cinsiyet = k.Cinsiyet,
                Ucret = sefer.Fiyat.Value,
                Durum = iptal ? BiletDurumu.Iptal : BiletDurumu.Aktif,
                SatisTarihi = satis
            }).ToList()
        };
    }

    private static string YeniPnr(HashSet<string> pnrler)
    {
        string pnr;
        do pnr = PnrUretici.Uret(); while (!pnrler.Add(pnr));
        return pnr;
    }

    // TcKimlikNoAttribute'taki kurala uyan rastgele numara
    private static string TcUret(Random rastgele)
    {
        var h = new int[11];
        h[0] = rastgele.Next(1, 10);
        for (var i = 1; i < 9; i++) h[i] = rastgele.Next(10);
        h[9] = (((h[0] + h[2] + h[4] + h[6] + h[8]) * 7 - (h[1] + h[3] + h[5] + h[7])) % 10 + 10) % 10;
        h[10] = h.Take(10).Sum() % 10;
        var tc = string.Concat(h);
        return TcKimlikNoAttribute.GecerliMi(tc) ? tc : throw new InvalidOperationException("Geçersiz T.C. üretildi.");
    }
}
