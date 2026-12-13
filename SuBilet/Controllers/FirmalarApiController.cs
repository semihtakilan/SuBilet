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
    // Otobüs firmaları. Okumak giriş gerektirmez; değiştirmek yalnızca Admin'e açıktır.
    [Route("api/firmalar")]
    [ApiController]
    public class FirmalarApiController : ControllerBase
    {
        private readonly AppDbContext _context;

        public FirmalarApiController(AppDbContext context)
        {
            _context = context;
        }

        // GET /api/firmalar?aktif=true — filtresiz çağrı pasif firmaları da döner
        [HttpGet]
        [ProducesResponseType<IEnumerable<FirmaDto>>(StatusCodes.Status200OK)]
        public async Task<ActionResult<IEnumerable<FirmaDto>>> GetFirmalar([FromQuery] bool? aktif)
        {
            var firmalar = await _context.Firmalar
                .AsNoTracking()
                .Where(f => aktif == null || f.AktifMi == aktif)
                .ToListAsync();

            return Ok(firmalar.OrderBy(f => f.Ad, TurkceMetin.Sirali).Select(DtoyaCevir));
        }

        [HttpGet("{id:int}")]
        [ProducesResponseType<FirmaDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<FirmaDto>> GetFirma(int id)
        {
            var firma = await _context.Firmalar.FindAsync(id);
            return firma == null ? Bulunamadi(id) : Ok(DtoyaCevir(firma));
        }

        // Aynı adla firma varsa 409
        [HttpPost]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = Roller.Admin)]
        [ProducesResponseType<FirmaDto>(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<FirmaDto>> CreateFirma([FromBody] FirmaKayitDto dto)
        {
            if (await AdKullaniliyorAsync(dto.Ad, id: 0)) return AdCakismasi();

            var firma = new Firma();
            Aktar(dto, firma);
            _context.Firmalar.Add(firma);
            await _context.SaveChangesAsync();
            return CreatedAtAction(nameof(GetFirma), new { id = firma.Id }, DtoyaCevir(firma));
        }

        [HttpPut("{id:int}")]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = Roller.Admin)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> UpdateFirma(int id, [FromBody] FirmaKayitDto dto)
        {
            var firma = await _context.Firmalar.FindAsync(id);
            if (firma == null) return Bulunamadi(id);
            if (await AdKullaniliyorAsync(dto.Ad, id)) return AdCakismasi();

            Aktar(dto, firma);
            await _context.SaveChangesAsync();
            return NoContent();
        }

        // Otobüsü ya da seferi olan firma silinemez: 409 (bunun yerine aktifMi = false yapılır)
        [HttpDelete("{id:int}")]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = Roller.Admin)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> DeleteFirma(int id)
        {
            var firma = await _context.Firmalar.FindAsync(id);
            if (firma == null) return Bulunamadi(id);

            if (await _context.Otobusler.AnyAsync(o => o.FirmaId == id) || await _context.Seferler.AnyAsync(s => s.FirmaId == id))
                return Conflict(new { message = $"{firma.Ad} firmasının otobüs ya da seferleri olduğu için silinemez. Firmayı pasif yapabilirsiniz." });

            _context.Firmalar.Remove(firma);
            await _context.SaveChangesAsync();
            return NoContent();
        }

        private async Task<bool> AdKullaniliyorAsync(string ad, int id)
        {
            var digerAdlar = await _context.Firmalar.Where(f => f.Id != id).Select(f => f.Ad).ToListAsync();
            return digerAdlar.Contains(ad.Trim(), TurkceMetin.BuyukKucukDuyarsiz);
        }

        private static void Aktar(FirmaKayitDto dto, Firma firma)
        {
            firma.Ad = dto.Ad.Trim();
            firma.LogoUrl = dto.LogoUrl?.Trim();
            firma.Telefon = dto.Telefon.Trim();
            firma.Eposta = dto.Eposta.Trim();
            firma.AktifMi = dto.AktifMi;
        }

        private NotFoundObjectResult Bulunamadi(int id) =>
            NotFound(new { message = $"{id} numaralı firma bulunamadı." });

        private ConflictObjectResult AdCakismasi() =>
            Conflict(new { message = "Bu adla kayıtlı bir firma zaten var." });

        private static FirmaDto DtoyaCevir(Firma firma) => new()
        {
            Id = firma.Id,
            Ad = firma.Ad,
            LogoUrl = firma.LogoUrl,
            Telefon = firma.Telefon,
            Eposta = firma.Eposta,
            AktifMi = firma.AktifMi
        };
    }
}
