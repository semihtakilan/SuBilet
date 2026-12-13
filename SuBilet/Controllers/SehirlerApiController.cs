using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SuBilet.Data;
using SuBilet.DTOs;
using SuBilet.Models;
using SuBilet.Servisler;

namespace SuBilet.Controllers
{
    // Şehirler. Okumak giriş gerektirmez (mobil arama ekranı); değiştirmek yalnızca Admin'e açıktır.
    [Route("api/sehirler")]
    [ApiController]
    public class SehirlerApiController : ControllerBase
    {
        private readonly AppDbContext _context;

        public SehirlerApiController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        [ProducesResponseType<IEnumerable<SehirDto>>(StatusCodes.Status200OK)]
        public async Task<ActionResult<IEnumerable<SehirDto>>> GetSehirler()
        {
            var sehirler = await _context.Sehirler.AsNoTracking().ToListAsync();

            // Web'deki arama formuyla aynı: Türkçe alfabe sırası (Ç, Ş, İ doğru yere gelsin)
            return Ok(sehirler.OrderBy(s => s.Ad, TurkceMetin.Sirali).Select(DtoyaCevir));
        }

        [HttpGet("{id:int}")]
        [ProducesResponseType<SehirDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<SehirDto>> GetSehir(int id)
        {
            var sehir = await _context.Sehirler.FindAsync(id);
            return sehir == null ? Bulunamadi(id) : Ok(DtoyaCevir(sehir));
        }

        // Aynı ad ya da plaka kodu kayıtlıysa 409
        [HttpPost]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = Roller.Admin)]
        [ProducesResponseType<SehirDto>(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<SehirDto>> CreateSehir([FromBody] SehirKayitDto dto)
        {
            var cakisma = await CakismaBulAsync(dto, id: 0);
            if (cakisma != null) return Conflict(new { message = cakisma });

            var sehir = new Sehir { Ad = dto.Ad.Trim(), PlakaKodu = dto.PlakaKodu };
            _context.Sehirler.Add(sehir);
            await _context.SaveChangesAsync();
            return CreatedAtAction(nameof(GetSehir), new { id = sehir.Id }, DtoyaCevir(sehir));
        }

        [HttpPut("{id:int}")]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = Roller.Admin)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> UpdateSehir(int id, [FromBody] SehirKayitDto dto)
        {
            var sehir = await _context.Sehirler.FindAsync(id);
            if (sehir == null) return Bulunamadi(id);

            var cakisma = await CakismaBulAsync(dto, id);
            if (cakisma != null) return Conflict(new { message = cakisma });

            sehir.Ad = dto.Ad.Trim();
            sehir.PlakaKodu = dto.PlakaKodu;
            await _context.SaveChangesAsync();
            return NoContent();
        }

        // Seferlerde kullanılan şehir silinemez: 409
        [HttpDelete("{id:int}")]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = Roller.Admin)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> DeleteSehir(int id)
        {
            var sehir = await _context.Sehirler.FindAsync(id);
            if (sehir == null) return Bulunamadi(id);

            if (await _context.Seferler.AnyAsync(s => s.KalkisSehirId == id || s.VarisSehirId == id))
                return Conflict(new { message = $"{sehir.Ad} seferlerde kullanıldığı için silinemez." });

            _context.Sehirler.Remove(sehir);
            await _context.SaveChangesAsync();
            return NoContent();
        }

        private async Task<string?> CakismaBulAsync(SehirKayitDto dto, int id)
        {
            var digerSehirler = await _context.Sehirler.AsNoTracking().Where(s => s.Id != id).ToListAsync();

            var ad = TurkceMetin.Sadelestir(dto.Ad.Trim());
            if (digerSehirler.Any(s => TurkceMetin.Sadelestir(s.Ad) == ad))
                return "Bu şehir zaten kayıtlı.";

            var ayniPlakali = digerSehirler.FirstOrDefault(s => s.PlakaKodu == dto.PlakaKodu);
            return ayniPlakali == null ? null : $"Bu plaka kodu {ayniPlakali.Ad} şehrine ait.";
        }

        private NotFoundObjectResult Bulunamadi(int id) =>
            NotFound(new { message = $"{id} numaralı şehir bulunamadı." });

        private static SehirDto DtoyaCevir(Sehir sehir) =>
            new() { Id = sehir.Id, Ad = sehir.Ad, PlakaKodu = sehir.PlakaKodu ?? 0 };
    }
}
