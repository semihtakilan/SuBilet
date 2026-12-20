using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using SuBilet.Models;
using SuBilet.Tests.Altyapi;
using static SuBilet.Tests.Altyapi.TestVerisi;

namespace SuBilet.Tests;

// Web sitesinin akışları, tarayıcının yaptığı gibi formlar doldurularak.
[Collection(UygulamaKoleksiyonu.Ad)]
public partial class WebSenaryolari(SuBiletFabrikasi fabrika)
{
    private const int Bursa = 16;
    private const int Eskisehir = 26;

    [Fact]
    public async Task Ziyaretci_kayit_olur_bilet_alir_PNR_ile_sorgular_PDF_indirir_ve_iptal_eder()
    {
        var sefer = await SeferEkleAsync(fabrika, TimeSpan.FromDays(3), kalkisSehirId: Bursa, varisSehirId: Eskisehir);
        var tarayici = new WebIstemcisi(fabrika);

        // Ana sayfa ve arama sonuçları
        Assert.Contains("Sefer Ara", await tarayici.SayfaAsync("/"));
        var tarih = sefer.KalkisZamani!.Value.ToString("yyyy-MM-dd");
        var sonuclar = await tarayici.SayfaAsync($"/Seferler?KalkisSehirId={Bursa}&VarisSehirId={Eskisehir}&Tarih={tarih}");
        Assert.Contains($"/Seferler/Koltuklar/{sefer.Id}", sonuclar);

        // Koltuk haritası giriş istemez; yolcu bilgileri adımı giriş ister
        Assert.Contains("koltuk", await tarayici.SayfaAsync($"/Seferler/Koltuklar/{sefer.Id}"), StringComparison.OrdinalIgnoreCase);
        var yolcuSayfasi = $"/Seferler/YolcuBilgileri/{sefer.Id}?koltuklar[0].KoltukNo=1&koltuklar[0].Cinsiyet=2";
        Assert.Contains("/Hesap/Giris", WebIstemcisi.Yonlendirme(await tarayici.Http.GetAsync(yolcuSayfasi)));

        // Kayıt olan yolcunun oturumu açılır
        var kayit = await tarayici.FormGonderAsync("/Hesap/Kayit", "/Hesap/Kayit",
        [
            new("Ad", "Zeynep"), new("Soyad", "Çelik"), new("Eposta", YeniEposta("web")),
            new("Telefon", "0533 765 43 21"), new("Sifre", "Deneme.2026"), new("SifreTekrar", "Deneme.2026")
        ]);
        Assert.Equal("/", WebIstemcisi.Yonlendirme(kayit));

        // Yolcu bilgileri → ödeme
        var yolcu = await tarayici.FormGonderAsync(yolcuSayfasi, "/Seferler/YolcuBilgileri",
        [
            new("SeferId", sefer.Id.ToString()),
            new("Yolcular[0].KoltukNo", "1"), new("Yolcular[0].Cinsiyet", "2"),
            new("Yolcular[0].YolcuAd", "Zeynep"), new("Yolcular[0].YolcuSoyad", "Çelik"),
            new("Yolcular[0].TcKimlikNo", TcUret())
        ]);
        Assert.Equal("/Odeme", WebIstemcisi.Yonlendirme(yolcu));

        // Luhn kontrolünden geçmeyen kart reddedilir, bilet yazılmaz
        var hataliKart = await tarayici.FormGonderAsync("/Odeme", "/Odeme", Kart("4111 1111 1111 1112"));
        Assert.Equal(HttpStatusCode.OK, hataliKart.StatusCode);
        Assert.Equal(0, await AktifBiletSayisiAsync(sefer.Id));

        var odeme = await tarayici.FormGonderAsync("/Odeme", "/Odeme", Kart("4111 1111 1111 1111"));
        var onayAdresi = WebIstemcisi.Yonlendirme(odeme);
        Assert.StartsWith("/Biletler/Onay/", onayAdresi);

        var pnr = PnrKalibi().Match(await tarayici.SayfaAsync(onayAdresi)).Groups[1].Value;
        Assert.Matches("^[A-Z0-9]{6}$", pnr);
        await using (var db = fabrika.YeniBaglam())
        {
            var odemeKaydi = db.Odemeler.Single(o => o.Id == int.Parse(onayAdresi.Split('/').Last()));
            Assert.Equal("1111", odemeKaydi.KartSonDortHane);
        }

        var biletlerim = await tarayici.SayfaAsync("/Biletler");
        Assert.Contains(pnr, biletlerim);

        // Üye olmayan biri PNR + soyadla bileti bulur ve PDF'ini indirir
        var ziyaretci = new WebIstemcisi(fabrika);
        var sorgu = await ziyaretci.FormGonderAsync("/Biletler/Sorgula", "/Biletler/Sorgula",
            [new("PnrKodu", pnr), new("YolcuSoyad", "çelik")]);
        var sorguSayfasi = WebUtility.HtmlDecode(await sorgu.Content.ReadAsStringAsync());
        Assert.Contains("Zeynep Çelik", sorguSayfasi);
        Assert.Contains("Aktif Bilet", sorguSayfasi);

        var pdf = await ziyaretci.Http.GetAsync($"/Biletler/PdfIndir?pnr={pnr}&soyad=Çelik");
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);

        // Biletlerim'den iptal: bilet İptal sekmesine geçer, ödeme iade edilir
        var biletId = IptalFormuKalibi().Match(biletlerim).Groups[1].Value;
        var iptal = await tarayici.FormGonderAsync("/Biletler", $"/Biletler/Iptal/{biletId}", []);
        Assert.Equal("/Biletler?sekme=Iptal", WebIstemcisi.Yonlendirme(iptal));
        var iptalSekmesi = await tarayici.SayfaAsync("/Biletler?sekme=Iptal");
        Assert.Contains(pnr, iptalSekmesi);
        Assert.Contains("Bilet iptal edildi", iptalSekmesi);
        Assert.Equal(0, await AktifBiletSayisiAsync(sefer.Id));
    }

    [Fact]
    public async Task Yonetim_ve_firma_paneli_yetkisiz_kullaniciya_kapali()
    {
        var ziyaretci = new WebIstemcisi(fabrika);
        Assert.Contains("/Hesap/Giris", WebIstemcisi.Yonlendirme(await ziyaretci.Http.GetAsync("/Admin")));

        var yolcuHesabi = await YolcuKaydetAsync(fabrika.CreateClient());
        var yolcu = await GirisYapmisAsync(yolcuHesabi.Kullanici.Eposta, "Deneme.2026");
        Assert.Contains("/Hesap/ErisimEngellendi", WebIstemcisi.Yonlendirme(await yolcu.Http.GetAsync("/Admin")));
        Assert.Contains("/Hesap/ErisimEngellendi", WebIstemcisi.Yonlendirme(await yolcu.Http.GetAsync("/FirmaPaneli")));

        var yonetici = await GirisYapmisAsync(SuBiletFabrikasi.YoneticiEposta, SuBiletFabrikasi.YoneticiSifre);
        await yonetici.SayfaAsync("/Admin");
        await yonetici.SayfaAsync("/Admin/Rapor");
        await yonetici.SayfaAsync("/Admin/Kullanicilar");
    }

    [Fact]
    public async Task Hatali_sifreyle_giris_yapilamaz()
    {
        var hesap = await YolcuKaydetAsync(fabrika.CreateClient());
        var tarayici = new WebIstemcisi(fabrika);
        var giris = await tarayici.FormGonderAsync("/Hesap/Giris", "/Hesap/Giris",
            [new("Eposta", hesap.Kullanici.Eposta), new("Sifre", "Yanlis.Sifre1")]);

        Assert.Equal(HttpStatusCode.OK, giris.StatusCode);
        Assert.Contains("E-posta veya şifre hatalı.", WebUtility.HtmlDecode(await giris.Content.ReadAsStringAsync()));
    }

    [Fact]
    public async Task Yonetici_panelden_seferi_iptal_edince_biletler_iade_edilir_guzergah_degistirilemez()
    {
        var sefer = await SeferEkleAsync(fabrika, TimeSpan.FromDays(5), kalkisSehirId: Bursa, varisSehirId: Eskisehir);
        var baskaOtobus = await SeferEkleAsync(fabrika, TimeSpan.FromDays(6));
        var yolcu = fabrika.CreateClient().TokenIle((await YolcuKaydetAsync(fabrika.CreateClient())).Token);
        var satis = await yolcu.PostAsync("/api/biletler", System.Net.Http.Json.JsonContent.Create(new
        {
            seferId = sefer.Id,
            kartSonDortHane = "4242",
            yolcular = new[] { Yolcu(4, Cinsiyet.Erkek) }
        }));
        Assert.Equal(HttpStatusCode.Created, satis.StatusCode);

        var yonetici = await GirisYapmisAsync(SuBiletFabrikasi.YoneticiEposta, SuBiletFabrikasi.YoneticiSifre);
        var formSayfasi = $"/Admin/Sefer/Edit/{sefer.Id}";

        // Bileti satılmış seferin otobüsü değiştirilemez
        var otobusDegisti = await yonetici.FormGonderAsync(formSayfasi, formSayfasi,
            SeferFormu(sefer, baskaOtobus.OtobusId!.Value, SeferDurumu.Aktif));
        Assert.Equal(HttpStatusCode.OK, otobusDegisti.StatusCode);
        Assert.Contains("güzergâhı değiştirilemez", WebUtility.HtmlDecode(await otobusDegisti.Content.ReadAsStringAsync()));

        // Sefer iptali biletleri iptal edip ödemeyi iade eder
        var iptal = await yonetici.FormGonderAsync(formSayfasi, formSayfasi,
            SeferFormu(sefer, sefer.OtobusId!.Value, SeferDurumu.Iptal));
        Assert.Equal("/Admin/Sefer", WebIstemcisi.Yonlendirme(iptal));

        await using var db = fabrika.YeniBaglam();
        var bilet = db.Biletler.Single(b => b.SeferId == sefer.Id);
        Assert.Equal(BiletDurumu.Iptal, bilet.Durum);
        Assert.Equal(OdemeDurumu.Iade, db.Odemeler.Single(o => o.Id == bilet.OdemeId).Durum);
    }

    private async Task<WebIstemcisi> GirisYapmisAsync(string eposta, string sifre)
    {
        var tarayici = new WebIstemcisi(fabrika);
        var giris = await tarayici.FormGonderAsync("/Hesap/Giris", "/Hesap/Giris",
            [new("Eposta", eposta), new("Sifre", sifre)]);
        Assert.Equal("/", WebIstemcisi.Yonlendirme(giris));
        return tarayici;
    }

    private async Task<int> AktifBiletSayisiAsync(int seferId)
    {
        await using var db = fabrika.YeniBaglam();
        return db.Biletler.Count(b => b.SeferId == seferId && b.Durum == BiletDurumu.Aktif);
    }

    private static KeyValuePair<string, string>[] Kart(string numara) =>
    [
        new("KartSahibi", "Zeynep Çelik"),
        new("KartNumarasi", numara),
        new("SonKullanmaTarihi", DateTime.Today.AddYears(2).ToString("MM/yy", CultureInfo.InvariantCulture)),
        new("Cvv", "123")
    ];

    private static KeyValuePair<string, string>[] SeferFormu(Sefer sefer, int otobusId, SeferDurumu durum) =>
    [
        new("Id", sefer.Id.ToString()),
        new("FirmaId", sefer.FirmaId!.Value.ToString()),
        new("OtobusId", otobusId.ToString()),
        new("KalkisSehirId", sefer.KalkisSehirId!.Value.ToString()),
        new("VarisSehirId", sefer.VarisSehirId!.Value.ToString()),
        new("KalkisZamani", sefer.KalkisZamani!.Value.ToString("yyyy-MM-ddTHH:mm")),
        new("TahminiVarisZamani", sefer.TahminiVarisZamani!.Value.ToString("yyyy-MM-ddTHH:mm")),
        new("Fiyat", "650"),
        new("Durum", ((int)durum).ToString())
    ];

    [GeneratedRegex(@"class=""sb-pnr"">([A-Z0-9]{6})<")]
    private static partial Regex PnrKalibi();

    [GeneratedRegex(@"action=""/Biletler/Iptal/(\d+)""")]
    private static partial Regex IptalFormuKalibi();
}
