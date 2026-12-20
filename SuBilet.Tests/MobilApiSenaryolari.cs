using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using SuBilet.DTOs;
using SuBilet.Models;
using SuBilet.Tests.Altyapi;
using static SuBilet.Tests.Altyapi.TestVerisi;

namespace SuBilet.Tests;

// Mobil uygulamanın kullandığı API akışları, baştan sona gerçek veritabanıyla.
[Collection(UygulamaKoleksiyonu.Ad)]
public class MobilApiSenaryolari(SuBiletFabrikasi fabrika)
{
    [Fact]
    public async Task Yolcu_kayit_olur_sefer_arar_bilet_alir_PNR_ile_sorgular_ve_iptal_eder()
    {
        var sefer = await SeferEkleAsync(fabrika, TimeSpan.FromDays(3), kalkisSehirId: 35, varisSehirId: 7);
        var istemci = fabrika.CreateClient();
        var hesap = await YolcuKaydetAsync(istemci, soyad: "Işık");
        istemci.TokenIle(hesap.Token);
        Assert.Equal([Roller.Yolcu], hesap.Kullanici.Roller);

        // Arama: sefer listede, koltukların hepsi boş
        var tarih = sefer.KalkisZamani!.Value.ToString("yyyy-MM-dd");
        var seferler = await istemci.GetFromJsonAsync<List<SeferResponseDto>>(
            $"/api/seferler?kalkisSehirId=35&varisSehirId=7&tarih={tarih}");
        var bulunan = Assert.Single(seferler!, s => s.Id == sefer.Id);
        Assert.Equal(39, bulunan.BosKoltukSayisi);
        Assert.Equal("İzmir", bulunan.KalkisSehirAd);

        // Satın alma: yan yana iki koltuk (2 ve 3). Aynı satın almadaki yolcuların cinsiyeti farklı olabilir.
        var satis = await istemci.PostAsJsonAsync("/api/biletler", new SatinAlmaIstegiDto
        {
            SeferId = sefer.Id,
            KartSonDortHane = "1111",
            Yolcular = [Yolcu(2, Cinsiyet.Erkek, "Işık"), Yolcu(3, Cinsiyet.Kadin, "Işık")]
        });
        Assert.Equal(HttpStatusCode.Created, satis.StatusCode);
        var yanit = (await satis.Content.ReadFromJsonAsync<BiletSatinAlYanitiDto>())!;
        Assert.Equal(1300m, yanit.ToplamTutar);
        Assert.Equal([2, 3], yanit.Biletler.Select(b => b.KoltukNo));
        Assert.All(yanit.Biletler, b => Assert.Matches("^[A-Z0-9]{6}$", b.PnrKodu));

        // Koltuk haritası satılan koltukları cinsiyetiyle gösterir
        var koltuklar = await istemci.GetFromJsonAsync<KoltukDurumuDto>($"/api/seferler/{sefer.Id}/koltuklar");
        Assert.Equal([(2, 1), (3, 2)], koltuklar!.DoluKoltuklar.OrderBy(k => k.KoltukNo).Select(k => (k.KoltukNo, k.Cinsiyet)));

        // Biletlerim
        var biletlerim = await istemci.GetFromJsonAsync<List<BiletDto>>("/api/biletler");
        Assert.Equal(2, biletlerim!.Count);
        Assert.All(biletlerim, b => Assert.True(b.IptalEdilebilir));

        // Üye olmadan PNR + soyad: küçük harf ve Türkçe harf farkı önemli değil, T.C. maskeli döner
        var anonim = fabrika.CreateClient();
        var pnr = yanit.Biletler[0].PnrKodu;
        var sorgu = await anonim.GetFromJsonAsync<BiletDto>($"/api/biletler/sorgula?pnr={pnr.ToLowerInvariant()}&soyad=ışık");
        Assert.Equal(pnr, sorgu!.PnrKodu);
        Assert.Contains("*", sorgu.TcKimlikNo);
        Assert.Equal(HttpStatusCode.NotFound,
            (await anonim.GetAsync($"/api/biletler/sorgula?pnr={pnr}&soyad=Başka")).StatusCode);

        // İlk bilet iptal: ödeme hâlâ Başarılı (bir bilet aktif). İkincisi de iptal: ödeme İade.
        var ilkIptal = await istemci.PostAsync($"/api/biletler/{yanit.Biletler[0].Id}/iptal", null);
        Assert.Equal(HttpStatusCode.OK, ilkIptal.StatusCode);
        Assert.Equal(OdemeDurumu.Basarili, await OdemeDurumuAsync(yanit.OdemeId));

        Assert.Equal(HttpStatusCode.OK, (await istemci.PostAsync($"/api/biletler/{yanit.Biletler[1].Id}/iptal", null)).StatusCode);
        Assert.Equal(OdemeDurumu.Iade, await OdemeDurumuAsync(yanit.OdemeId));

        // Aynı bilet iki kez iptal edilemez; koltuklar yeniden satışta
        Assert.Equal(HttpStatusCode.Conflict,
            (await istemci.PostAsync($"/api/biletler/{yanit.Biletler[0].Id}/iptal", null)).StatusCode);
        koltuklar = await istemci.GetFromJsonAsync<KoltukDurumuDto>($"/api/seferler/{sefer.Id}/koltuklar");
        Assert.Empty(koltuklar!.DoluKoltuklar);
    }

    [Fact]
    public async Task Ayni_koltuk_ikinci_kez_satilamaz()
    {
        var sefer = await SeferEkleAsync(fabrika, TimeSpan.FromDays(2));
        var birinci = fabrika.CreateClient().TokenIle((await YolcuKaydetAsync(fabrika.CreateClient())).Token);
        var ikinci = fabrika.CreateClient().TokenIle((await YolcuKaydetAsync(fabrika.CreateClient())).Token);

        var ilkSatis = await birinci.PostAsJsonAsync("/api/biletler", Istek(sefer.Id, Yolcu(5, Cinsiyet.Erkek)));
        Assert.Equal(HttpStatusCode.Created, ilkSatis.StatusCode);

        var ikinciSatis = await ikinci.PostAsJsonAsync("/api/biletler", Istek(sefer.Id, Yolcu(5, Cinsiyet.Erkek)));
        Assert.Equal(HttpStatusCode.Conflict, ikinciSatis.StatusCode);
        Assert.Contains("5 numaralı koltuk", await ikinciSatis.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Ayni_koltuga_ayni_anda_gelen_iki_istekten_yalnizca_biri_satilir()
    {
        var sefer = await SeferEkleAsync(fabrika, TimeSpan.FromDays(2));
        var istemciler = new List<HttpClient>();
        for (var i = 0; i < 5; i++)
        {
            istemciler.Add(fabrika.CreateClient().TokenIle((await YolcuKaydetAsync(fabrika.CreateClient())).Token));
        }

        var cevaplar = await Task.WhenAll(istemciler.Select(i =>
            i.PostAsJsonAsync("/api/biletler", Istek(sefer.Id, Yolcu(7, Cinsiyet.Kadin)))));

        Assert.Single(cevaplar, c => c.StatusCode == HttpStatusCode.Created);
        Assert.Equal(4, cevaplar.Count(c => c.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Yan_koltugu_baska_yolcuya_satilmis_koltuk_karsi_cinse_satilmaz()
    {
        var sefer = await SeferEkleAsync(fabrika, TimeSpan.FromDays(2));
        var birinci = fabrika.CreateClient().TokenIle((await YolcuKaydetAsync(fabrika.CreateClient())).Token);
        var ikinci = fabrika.CreateClient().TokenIle((await YolcuKaydetAsync(fabrika.CreateClient())).Token);

        Assert.Equal(HttpStatusCode.Created,
            (await birinci.PostAsJsonAsync("/api/biletler", Istek(sefer.Id, Yolcu(2, Cinsiyet.Erkek)))).StatusCode);

        var kadin = await ikinci.PostAsJsonAsync("/api/biletler", Istek(sefer.Id, Yolcu(3, Cinsiyet.Kadin)));
        Assert.Equal(HttpStatusCode.Conflict, kadin.StatusCode);
        Assert.Contains("farklı cinsiyetten", await kadin.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.Created,
            (await ikinci.PostAsJsonAsync("/api/biletler", Istek(sefer.Id, Yolcu(3, Cinsiyet.Erkek)))).StatusCode);
    }

    [Fact]
    public async Task Kalkisa_bir_saatten_az_kalan_bilet_iptal_edilemez()
    {
        var sefer = await SeferEkleAsync(fabrika, TimeSpan.FromMinutes(40));
        var istemci = fabrika.CreateClient().TokenIle((await YolcuKaydetAsync(fabrika.CreateClient())).Token);

        var satis = await istemci.PostAsJsonAsync("/api/biletler", Istek(sefer.Id, Yolcu(1, Cinsiyet.Erkek)));
        Assert.Equal(HttpStatusCode.Created, satis.StatusCode);
        var biletId = (await satis.Content.ReadFromJsonAsync<BiletSatinAlYanitiDto>())!.Biletler[0].Id;

        var iptal = await istemci.PostAsync($"/api/biletler/{biletId}/iptal", null);
        Assert.Equal(HttpStatusCode.Conflict, iptal.StatusCode);
        Assert.Contains("1 saatten az", await iptal.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Bilet_almak_ve_baskasinin_biletini_iptal_etmek_icin_yetki_gerekir()
    {
        var sefer = await SeferEkleAsync(fabrika, TimeSpan.FromDays(2));
        var anonim = fabrika.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anonim.PostAsJsonAsync("/api/biletler", Istek(sefer.Id, Yolcu(1, Cinsiyet.Erkek)))).StatusCode);

        var sahibi = fabrika.CreateClient().TokenIle((await YolcuKaydetAsync(fabrika.CreateClient())).Token);
        var satis = await sahibi.PostAsJsonAsync("/api/biletler", Istek(sefer.Id, Yolcu(1, Cinsiyet.Erkek)));
        var biletId = (await satis.Content.ReadFromJsonAsync<BiletSatinAlYanitiDto>())!.Biletler[0].Id;

        var baskasi = fabrika.CreateClient().TokenIle((await YolcuKaydetAsync(fabrika.CreateClient())).Token);
        Assert.Equal(HttpStatusCode.Forbidden, (await baskasi.PostAsync($"/api/biletler/{biletId}/iptal", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonim.PostAsync($"/api/biletler/{biletId}/iptal", null)).StatusCode);
    }

    [Fact]
    public async Task Sefer_ekleme_yalnizca_yonetici_ve_kendi_firmasinin_yetkilisine_acik()
    {
        var mevcut = await SeferEkleAsync(fabrika, TimeSpan.FromDays(5));
        var yeni = new SeferCreateDto
        {
            FirmaId = AnadoluEkspres,
            OtobusId = mevcut.OtobusId!.Value,
            KalkisSehirId = Ankara,
            VarisSehirId = Istanbul,
            KalkisZamani = DateTime.Now.AddDays(6),
            TahminiVarisZamani = DateTime.Now.AddDays(6).AddHours(6),
            Fiyat = 700m
        };

        Assert.Equal(HttpStatusCode.Unauthorized,
            (await fabrika.CreateClient().PostAsJsonAsync("/api/seferler", yeni)).StatusCode);

        var yolcu = fabrika.CreateClient().TokenIle((await YolcuKaydetAsync(fabrika.CreateClient())).Token);
        Assert.Equal(HttpStatusCode.Forbidden, (await yolcu.PostAsJsonAsync("/api/seferler", yeni)).StatusCode);

        // Başka firmanın (Ege Yıldızı) yetkilisi Anadolu Ekspres'e sefer ekleyemez
        var baskaFirma = fabrika.CreateClient().TokenIle(await FirmaYetkilisiTokeniAsync(EgeYildizi));
        Assert.Equal(HttpStatusCode.Forbidden, (await baskaFirma.PostAsJsonAsync("/api/seferler", yeni)).StatusCode);

        var kendiFirmasi = fabrika.CreateClient().TokenIle(await FirmaYetkilisiTokeniAsync(AnadoluEkspres));
        Assert.Equal(HttpStatusCode.Created, (await kendiFirmasi.PostAsJsonAsync("/api/seferler", yeni)).StatusCode);

        var yonetici = fabrika.CreateClient().TokenIle(await YoneticiTokeniAsync(fabrika.CreateClient()));
        var cevap = await yonetici.PostAsJsonAsync("/api/seferler", yeni);
        Assert.Equal(HttpStatusCode.Created, cevap.StatusCode);
        var eklenen = (await cevap.Content.ReadFromJsonAsync<SeferResponseDto>())!;
        Assert.Equal(HttpStatusCode.NoContent, (await yonetici.DeleteAsync($"/api/seferler/{eklenen.Id}")).StatusCode);
    }

    [Fact]
    public async Task Sefer_iptal_edilince_biletleri_iptal_edilir_ve_odemeleri_iade_edilir()
    {
        var sefer = await SeferEkleAsync(fabrika, TimeSpan.FromDays(4));
        var birinci = fabrika.CreateClient().TokenIle((await YolcuKaydetAsync(fabrika.CreateClient())).Token);
        var ikinci = fabrika.CreateClient().TokenIle((await YolcuKaydetAsync(fabrika.CreateClient())).Token);

        var satis1 = await (await birinci.PostAsJsonAsync("/api/biletler",
            Istek(sefer.Id, Yolcu(2, Cinsiyet.Erkek), Yolcu(3, Cinsiyet.Erkek)))).Content.ReadFromJsonAsync<BiletSatinAlYanitiDto>();
        var satis2 = await (await ikinci.PostAsJsonAsync("/api/biletler",
            Istek(sefer.Id, Yolcu(10, Cinsiyet.Kadin)))).Content.ReadFromJsonAsync<BiletSatinAlYanitiDto>();

        var yonetici = fabrika.CreateClient().TokenIle(await YoneticiTokeniAsync(fabrika.CreateClient()));
        var guncelleme = new SeferUpdateDto
        {
            FirmaId = sefer.FirmaId!.Value,
            OtobusId = sefer.OtobusId!.Value,
            KalkisSehirId = sefer.KalkisSehirId!.Value,
            VarisSehirId = sefer.VarisSehirId!.Value,
            KalkisZamani = sefer.KalkisZamani!.Value,
            TahminiVarisZamani = sefer.TahminiVarisZamani!.Value,
            Fiyat = sefer.Fiyat!.Value,
            Durum = SeferDurumu.Iptal
        };
        Assert.Equal(HttpStatusCode.NoContent, (await yonetici.PutAsJsonAsync($"/api/seferler/{sefer.Id}", guncelleme)).StatusCode);

        Assert.Equal(OdemeDurumu.Iade, await OdemeDurumuAsync(satis1!.OdemeId));
        Assert.Equal(OdemeDurumu.Iade, await OdemeDurumuAsync(satis2!.OdemeId));

        var biletler = await birinci.GetFromJsonAsync<List<BiletDto>>("/api/biletler");
        Assert.All(biletler!, b =>
        {
            Assert.Equal((int)BiletDurumu.Iptal, b.DurumId);
            Assert.Equal((int)SeferDurumu.Iptal, b.Sefer.DurumId);
            Assert.False(b.IptalEdilebilir);
        });

        // İptal edilen sefer aramada çıkmaz
        var tarih = sefer.KalkisZamani!.Value.ToString("yyyy-MM-dd");
        var seferler = await birinci.GetFromJsonAsync<List<SeferResponseDto>>(
            $"/api/seferler?kalkisSehirId={Istanbul}&varisSehirId={Ankara}&tarih={tarih}");
        Assert.DoesNotContain(seferler!, s => s.Id == sefer.Id);
    }

    [Fact]
    public async Task Panel_ozeti_yalnizca_yoneticiye_acik()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await fabrika.CreateClient().GetAsync("/api/panel/ozet")).StatusCode);

        var yolcu = fabrika.CreateClient().TokenIle((await YolcuKaydetAsync(fabrika.CreateClient())).Token);
        Assert.Equal(HttpStatusCode.Forbidden, (await yolcu.GetAsync("/api/panel/ozet")).StatusCode);

        var yonetici = fabrika.CreateClient().TokenIle(await YoneticiTokeniAsync(fabrika.CreateClient()));
        var ozet = await yonetici.GetFromJsonAsync<Dictionary<string, int>>("/api/panel/ozet");
        Assert.Equal(81, ozet!["sehirSayisi"]);
        Assert.True(ozet["firmaSayisi"] >= 5);
    }

    private static SatinAlmaIstegiDto Istek(int seferId, params YolcuIstegiDto[] yolcular) => new()
    {
        SeferId = seferId,
        KartSonDortHane = "1111",
        Yolcular = yolcular.ToList()
    };

    private async Task<OdemeDurumu> OdemeDurumuAsync(int odemeId)
    {
        await using var db = fabrika.YeniBaglam();
        return (await db.Odemeler.FindAsync(odemeId))!.Durum;
    }

    // Yeni bir yolcuyu firmanın yetkilisi yapar (yönetim panelindeki "Yetkili Yap" ile aynı) ve token'ını döner
    private async Task<string> FirmaYetkilisiTokeniAsync(int firmaId)
    {
        var istemci = fabrika.CreateClient();
        var hesap = await YolcuKaydetAsync(istemci);

        using (var kapsam = fabrika.Kapsam())
        {
            var kullanicilar = kapsam.ServiceProvider.GetRequiredService<UserManager<Kullanici>>();
            var kullanici = (await kullanicilar.FindByEmailAsync(hesap.Kullanici.Eposta))!;
            kullanici.FirmaId = firmaId;
            await kullanicilar.UpdateAsync(kullanici);
            await kullanicilar.AddToRoleAsync(kullanici, Roller.FirmaYetkilisi);
        }

        return await TokenAlAsync(istemci, hesap.Kullanici.Eposta, "Deneme.2026");
    }
}
