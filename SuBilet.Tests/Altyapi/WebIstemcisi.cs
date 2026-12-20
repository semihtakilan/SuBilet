using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace SuBilet.Tests.Altyapi;

// Tarayıcı gibi davranan istemci: çerezleri saklar, formu göndermeden önce sayfadaki
// anti-forgery token'ını okur. Yönlendirmeler izlenmez; testler nereye gidildiğini kontrol eder.
public partial class WebIstemcisi
{
    public HttpClient Http { get; }

    public WebIstemcisi(SuBiletFabrikasi fabrika)
    {
        Http = fabrika.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });
    }

    public async Task<string> SayfaAsync(string adres, HttpStatusCode beklenen = HttpStatusCode.OK)
    {
        var cevap = await Http.GetAsync(adres);
        Assert.Equal(beklenen, cevap.StatusCode);
        return WebUtility.HtmlDecode(await cevap.Content.ReadAsStringAsync());
    }

    // Formun bulunduğu sayfayı açar, token'ı alır ve formu gönderir
    public async Task<HttpResponseMessage> FormGonderAsync(
        string sayfa, string hedef, IEnumerable<KeyValuePair<string, string>> alanlar)
    {
        var html = await SayfaAsync(sayfa);
        var token = TokenKalibi().Match(html);
        Assert.True(token.Success, $"{sayfa} sayfasında anti-forgery token'ı yok.");

        var govde = alanlar.Append(new("__RequestVerificationToken", token.Groups[1].Value));
        return await Http.PostAsync(hedef, new FormUrlEncodedContent(govde));
    }

    public static string Yonlendirme(HttpResponseMessage cevap)
    {
        Assert.Equal(HttpStatusCode.Redirect, cevap.StatusCode);
        return cevap.Headers.Location!.OriginalString;
    }

    [GeneratedRegex(@"name=""__RequestVerificationToken"" type=""hidden"" value=""([^""]+)""")]
    private static partial Regex TokenKalibi();
}
