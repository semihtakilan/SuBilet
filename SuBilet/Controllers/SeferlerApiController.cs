using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SuBilet.Data;
using SuBilet.DTOs;
using SuBilet.Models;
using SuBilet.Servisler;

namespace SuBilet.Controllers
{
    [Route("api/seferler")]
    [ApiController]
    public class SeferlerApiController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly KoltukDurumServisi _koltukDurumServisi;

        public SeferlerApiController(AppDbContext context, KoltukDurumServisi koltukDurumServisi)
        {
            _context = context;
            _koltukDurumServisi = koltukDurumServisi;
        }

        // Filtresiz çağrı tüm seferleri döner (yönetim). Mobil arama kalkış/varış şehri ve tarih verir;
        // filtre verilince yalnızca satıştaki (aktif ve kalkmamış) seferler, kalkış saatine göre döner.
        // Örnek: GET /api/seferler?kalkisSehirId=6&varisSehirId=34&tarih=2026-12-10
        [HttpGet]
        public async Task<ActionResult<IEnumerable<SeferResponseDto>>> GetSeferler(
            [FromQuery] int? kalkisSehirId, [FromQuery] int? varisSehirId, [FromQuery] DateOnly? tarih)
        {
            var sorgu = _context.Seferler
                .AsNoTracking()
                .Include(s => s.Firma)
                .Include(s => s.Otobus)
                .Include(s => s.KalkisSehir)
                .Include(s => s.VarisSehir)
                .AsQueryable();

            if (kalkisSehirId.HasValue || varisSehirId.HasValue || tarih.HasValue)
            {
                var simdi = DateTime.Now;
                sorgu = sorgu.Where(s => s.Durum == SeferDurumu.Aktif && s.KalkisZamani > simdi);

                if (kalkisSehirId.HasValue)
                    sorgu = sorgu.Where(s => s.KalkisSehirId == kalkisSehirId);
                if (varisSehirId.HasValue)
                    sorgu = sorgu.Where(s => s.VarisSehirId == varisSehirId);
                if (tarih.HasValue)
                {
                    var gunBasi = tarih.Value.ToDateTime(TimeOnly.MinValue);
                    sorgu = sorgu.Where(s => s.KalkisZamani >= gunBasi && s.KalkisZamani < gunBasi.AddDays(1));
                }

                sorgu = sorgu.OrderBy(s => s.KalkisZamani);
            }

            var seferler = await sorgu.ToListAsync();
            var doluKoltuklar = await DoluKoltukSayilariAsync(seferler.Select(s => s.Id).ToList());
            return Ok(seferler.Select(s => MapToResponseDto(s, doluKoltuklar.GetValueOrDefault(s.Id))));
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<SeferResponseDto>> GetSefer(int id)
        {
            var sefer = await _context.Seferler
                .Include(s => s.Firma)
                .Include(s => s.Otobus)
                .Include(s => s.KalkisSehir)
                .Include(s => s.VarisSehir)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (sefer == null)
                return NotFound(new { message = $"{id} numaralı sefer bulunamadı." });

            var doluKoltuklar = await DoluKoltukSayilariAsync(new List<int> { id });
            return Ok(MapToResponseDto(sefer, doluKoltuklar.GetValueOrDefault(id)));
        }

        // GET /api/seferler/5/koltuklar — mobil koltuk haritası için otobüsün düzeni ve satılmış koltuklar.
        // Cinsiyet yan koltuk kuralı için döner (1 erkek, 2 kadın); yolcunun kimliği dönmez.
        [HttpGet("{id}/koltuklar")]
        [ProducesResponseType<KoltukDurumuDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<KoltukDurumuDto>> GetKoltuklar(int id)
        {
            var sefer = await _context.Seferler
                .AsNoTracking()
                .Include(s => s.Otobus)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (sefer?.Otobus?.KoltukDuzeni is not { } duzen || sefer.Otobus.KoltukSayisi is not { } koltukSayisi)
                return NotFound(new { message = $"{id} numaralı sefer ya da otobüsü bulunamadı." });

            var doluKoltuklar = await _koltukDurumServisi.DoluKoltuklariGetirAsync(id);

            return Ok(new KoltukDurumuDto
            {
                KoltukDuzeni = (int)duzen,
                KoltukSayisi = koltukSayisi,
                DoluKoltuklar = doluKoltuklar
                    .OrderBy(k => k.Key)
                    .Select(k => new DoluKoltukDto { KoltukNo = k.Key, Cinsiyet = (int)k.Value })
                    .ToList()
            });
        }

        [HttpPost]
        public async Task<ActionResult<SeferResponseDto>> CreateSefer([FromBody] SeferCreateDto dto)
        {
            var hata = await SeferDogrulaAsync(dto);
            if (hata != null) return BadRequest(new { message = hata });

            var sefer = new Sefer
            {
                FirmaId = dto.FirmaId,
                OtobusId = dto.OtobusId,
                KalkisSehirId = dto.KalkisSehirId,
                VarisSehirId = dto.VarisSehirId,
                KalkisZamani = dto.KalkisZamani,
                TahminiVarisZamani = dto.TahminiVarisZamani,
                Fiyat = dto.Fiyat,
                Durum = dto.Durum
            };

            _context.Seferler.Add(sefer);
            await _context.SaveChangesAsync();

            await _context.Entry(sefer).Reference(s => s.Firma).LoadAsync();
            await _context.Entry(sefer).Reference(s => s.Otobus).LoadAsync();
            await _context.Entry(sefer).Reference(s => s.KalkisSehir).LoadAsync();
            await _context.Entry(sefer).Reference(s => s.VarisSehir).LoadAsync();

            return CreatedAtAction(nameof(GetSefer), new { id = sefer.Id }, MapToResponseDto(sefer));
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateSefer(int id, [FromBody] SeferUpdateDto dto)
        {
            var sefer = await _context.Seferler.FindAsync(id);
            if (sefer == null)
                return NotFound(new { message = $"{id} numaralı sefer bulunamadı." });

            var hata = await SeferDogrulaAsync(dto);
            if (hata != null) return BadRequest(new { message = hata });

            sefer.FirmaId = dto.FirmaId;
            sefer.OtobusId = dto.OtobusId;
            sefer.KalkisSehirId = dto.KalkisSehirId;
            sefer.VarisSehirId = dto.VarisSehirId;
            sefer.KalkisZamani = dto.KalkisZamani;
            sefer.TahminiVarisZamani = dto.TahminiVarisZamani;
            sefer.Fiyat = dto.Fiyat;
            sefer.Durum = dto.Durum;

            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteSefer(int id)
        {
            var sefer = await _context.Seferler.FindAsync(id);
            if (sefer == null)
                return NotFound(new { message = $"{id} numaralı sefer bulunamadı." });

            bool biletVarMi = await _context.Biletler.AnyAsync(b => b.SeferId == id);
            if (biletVarMi)
            {
                return Conflict(new { message = "Bu sefere ait satılmış veya rezerve bilet bulunduğu için sefer silinemez." });
            }

            _context.Seferler.Remove(sefer);
            await _context.SaveChangesAsync();
            return NoContent();
        }

        private async Task<string?> SeferDogrulaAsync(SeferCreateDto dto)
        {
            if (dto.KalkisSehirId == dto.VarisSehirId)
                return "Kalkış ve varış şehirleri aynı olamaz.";

            if (dto.TahminiVarisZamani <= dto.KalkisZamani)
                return "Tahmini varış zamanı kalkış zamanından sonra olmalıdır.";

            if (dto.KalkisZamani < DateTime.Now)
                return "Geçmiş bir tarihe sefer tanımlanamaz.";

            bool firmaVarMi = await _context.Firmalar.AnyAsync(f => f.Id == dto.FirmaId);
            if (!firmaVarMi) return "Belirtilen firma bulunamadı.";

            var otobus = await _context.Otobusler.FindAsync(dto.OtobusId);
            if (otobus == null) return "Belirtilen otobüs bulunamadı.";

            if (otobus.FirmaId != dto.FirmaId)
                return "Seçilen otobüs belirtilen firmaya ait değil.";

            if (!Enum.IsDefined(typeof(SeferDurumu), dto.Durum))
                return "Geçersiz sefer durumu değeri.";

            return null;
        }

        // İptal edilen biletler koltuğu boşaltır; yalnızca aktif biletler sayılır
        private Task<Dictionary<int, int>> DoluKoltukSayilariAsync(List<int> seferIdleri) =>
            _context.Biletler
                .Where(b => seferIdleri.Contains(b.SeferId) && b.Durum == BiletDurumu.Aktif)
                .GroupBy(b => b.SeferId)
                .ToDictionaryAsync(g => g.Key, g => g.Count());

        private static SeferResponseDto MapToResponseDto(Sefer sefer, int doluKoltukSayisi = 0)
        {
            return new SeferResponseDto
            {
                Id = sefer.Id,
                FirmaId = sefer.FirmaId ?? 0,
                FirmaAd = sefer.Firma?.Ad ?? string.Empty,
                OtobusId = sefer.OtobusId ?? 0,
                OtobusPlaka = sefer.Otobus?.Plaka ?? string.Empty,
                KalkisSehirId = sefer.KalkisSehirId ?? 0,
                KalkisSehirAd = sefer.KalkisSehir?.Ad ?? string.Empty,
                VarisSehirId = sefer.VarisSehirId ?? 0,
                VarisSehirAd = sefer.VarisSehir?.Ad ?? string.Empty,
                KalkisZamani = sefer.KalkisZamani ?? DateTime.MinValue,
                TahminiVarisZamani = sefer.TahminiVarisZamani ?? DateTime.MinValue,
                Fiyat = sefer.Fiyat ?? 0,
                DurumId = (int)sefer.Durum,
                Durum = sefer.Durum.ToString(),
                FirmaLogoUrl = sefer.Firma?.LogoUrl,
                KoltukDuzeni = (int)(sefer.Otobus?.KoltukDuzeni ?? Models.KoltukDuzeni.IkiArtiIki),
                KoltukSayisi = sefer.Otobus?.KoltukSayisi ?? 0,
                BosKoltukSayisi = Math.Max((sefer.Otobus?.KoltukSayisi ?? 0) - doluKoltukSayisi, 0),
                Ozellikler = sefer.Otobus?.Ozellikler ?? new List<string>()
            };
        }
    }
}
