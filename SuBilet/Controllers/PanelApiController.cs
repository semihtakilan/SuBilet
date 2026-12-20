using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SuBilet.Data;
using SuBilet.Models;

namespace SuBilet.Controllers
{
    public class PanelOzetDto
    {
        public int SehirSayisi { get; set; }
        public int FirmaSayisi { get; set; }
        public int SeferSayisi { get; set; }
        public int BiletSayisi { get; set; }
    }

    // Yalnızca Admin rolüne açık yönetici paneli özet uç noktası.
    [Route("api/panel")]
    [ApiController]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = Roller.Admin)]
    public class PanelApiController : ControllerBase
    {
        private readonly AppDbContext _context;

        public PanelApiController(AppDbContext context)
        {
            _context = context;
        }

        // GET /api/panel/ozet — şehir, firma, sefer ve bilet sayıları.
        [HttpGet("ozet")]
        [ProducesResponseType<PanelOzetDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<ActionResult<PanelOzetDto>> Ozet()
        {
            return Ok(new PanelOzetDto
            {
                SehirSayisi = await _context.Sehirler.CountAsync(),
                FirmaSayisi = await _context.Firmalar.CountAsync(),
                SeferSayisi = await _context.Seferler.CountAsync(),
                BiletSayisi = await _context.Biletler.CountAsync()
            });
        }
    }
}