using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using SuBilet.Models.ViewModels;

namespace SuBilet.Controllers;

// Özel hata sayfaları (Program.cs):
//   - UseStatusCodePagesWithReExecute("/Hata/{0}"): gövdesiz 4xx/5xx cevapları (bulunamayan sayfa,
//     NotFound() dönen action, geçersiz form) buraya yeniden yönlendirilir. /api istekleri hariçtir.
//   - UseExceptionHandler("/Hata"): yakalanmayan hata. Hata, ara katman tarafından istek kimliğiyle
//     birlikte loglanır; kullanıcı yalnızca bu kimliği görür.
[AllowAnonymous]
[ApiExplorerSettings(IgnoreApi = true)]
public class HataController : Controller
{
    [Route("Hata/{durumKodu:int}")]
    public IActionResult Durum(int durumKodu)
    {
        Response.StatusCode = durumKodu;
        return View(HataViewModel.Olustur(durumKodu));
    }

    [Route("Hata")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Sunucu()
    {
        var istekKimligi = Activity.Current?.Id ?? HttpContext.TraceIdentifier;
        var hata = HttpContext.Features.Get<IExceptionHandlerPathFeature>();

        // Mobil uygulama da diğer API hataları gibi { message } bekler
        if (hata?.Path.StartsWith("/api", StringComparison.OrdinalIgnoreCase) == true)
        {
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { message = "Sunucuda beklenmeyen bir hata oluştu.", istekKimligi });
        }

        Response.StatusCode = StatusCodes.Status500InternalServerError;
        return View(nameof(Durum), HataViewModel.Olustur(StatusCodes.Status500InternalServerError, istekKimligi));
    }
}
