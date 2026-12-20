using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using SuBilet.Tests.Altyapi;

namespace SuBilet.Tests;

[Collection(UygulamaKoleksiyonu.Ad)]
public class HataSayfalariTestleri(SuBiletFabrikasi fabrika)
{
    [Theory]
    [InlineData("/boyle-bir-sayfa-yok")]
    [InlineData("/Seferler/Koltuklar/987654")]
    public async Task Bulunamayan_sayfada_ozel_404_sayfasi_gorunur(string adres)
    {
        var cevap = await fabrika.CreateClient().GetAsync(adres);

        Assert.Equal(HttpStatusCode.NotFound, cevap.StatusCode);
        var html = WebUtility.HtmlDecode(await cevap.Content.ReadAsStringAsync());
        Assert.Contains("Sayfa bulunamadı", html);
        Assert.Contains("Ana sayfaya dön", html);
    }

    [Fact]
    public async Task API_istekleri_HTML_hata_sayfasina_yonlendirilmez()
    {
        var istemci = fabrika.CreateClient();

        var olmayanUc = await istemci.GetAsync("/api/boyle-bir-uc-yok");
        Assert.Equal(HttpStatusCode.NotFound, olmayanUc.StatusCode);
        Assert.Empty(await olmayanUc.Content.ReadAsStringAsync());

        var olmayanSefer = await istemci.GetAsync("/api/seferler/987654");
        Assert.Equal(HttpStatusCode.NotFound, olmayanSefer.StatusCode);
        Assert.Equal("application/json", olmayanSefer.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Beklenmeyen_hatada_sayfa_500_ve_istek_kimligi_API_JSON_doner()
    {
        // Yalnızca bu testte, hata fırlatan bir controller eklenmiş uygulama
        var hataliUygulama = fabrika.WithWebHostBuilder(b => b.ConfigureServices(s =>
            s.AddControllersWithViews().AddApplicationPart(typeof(HataFirlatanController).Assembly)));
        var istemci = hataliUygulama.CreateClient();

        var sayfa = await istemci.GetAsync("/test/hata");
        Assert.Equal(HttpStatusCode.InternalServerError, sayfa.StatusCode);
        var html = WebUtility.HtmlDecode(await sayfa.Content.ReadAsStringAsync());
        Assert.Contains("Bir hata oluştu", html);
        Assert.Contains("Sorun sürerse bu kodu bize iletin", html);
        Assert.DoesNotContain("Test hatası", html);

        var api = await istemci.GetAsync("/api/test/hata");
        Assert.Equal(HttpStatusCode.InternalServerError, api.StatusCode);
        using var json = JsonDocument.Parse(await api.Content.ReadAsStringAsync());
        Assert.Equal("Sunucuda beklenmeyen bir hata oluştu.", json.RootElement.GetProperty("message").GetString());
    }
}

[ApiExplorerSettings(IgnoreApi = true)]
public class HataFirlatanController : Controller
{
    [HttpGet("/test/hata")]
    public IActionResult Sayfa() => throw new InvalidOperationException("Test hatası");

    [HttpGet("/api/test/hata")]
    public IActionResult Api() => throw new InvalidOperationException("Test hatası");
}
