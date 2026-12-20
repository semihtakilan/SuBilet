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
    // Seferler. Okumak giriş gerektirmez. Eklemek, güncellemek ve silmek Admin'e ve Firma Yetkilisi'ne açıktır;
    // Firma Yetkilisi yalnızca kendi firmasının seferlerini değiştirebilir (başka firmada 403).
    [Route("api/seferler")]
    [ApiController]
    public class SeferlerApiController : ControllerBase
    {
        private const string SeferYonetenler = Roller.Admin + "," + Roller.FirmaYetkilisi;

        private readonly AppDbContext _context;
        private readonly KoltukDurumServisi _koltukDurumServisi;
        private readonly BiletIptalServisi _biletIptalServisi;

        public SeferlerApiController(AppDbContext context, KoltukDurumServisi koltukDurumServisi,
            BiletIptalServisi biletIptalServisi)
        {
            _context = context;
            _koltukDurumServisi = koltukDurumServisi;
            _biletIptalServisi = biletIptalServisi;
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
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = SeferYonetenler)]
        [ProducesResponseType<SeferResponseDto>(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<ActionResult<SeferResponseDto>> CreateSefer([FromBody] SeferCreateDto dto)
        {
            if (!await FirmayiYonetebilirAsync(dto.FirmaId)) return FirmaYetkisiYok();

            var hata = await SeferDogrulaAsync(dto, yeniSefer: true);
            if (hata != null) return BadRequest(new { message = hata });

            var sefer = new Sefer
            {
                FirmaId = dto.FirmaId,
                OtobusId = dto.OtobusId,
                KalkisSehirId = dto.KalkisSehirId,
                VarisSehirId = dto.VarisSehirId,
                KalkisZamani = YerelSaat(dto.KalkisZamani),
                TahminiVarisZamani = YerelSaat(dto.TahminiVarisZamani),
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

        // Aktif bileti olan seferin firması, otobüsü ve güzergâhı değiştirilemez: 409 (firma paneliyle aynı kural)
        [HttpPut("{id}")]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = SeferYonetenler)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> UpdateSefer(int id, [FromBody] SeferUpdateDto dto)
        {
            var sefer = await _context.Seferler.FindAsync(id);
            if (sefer == null)
                return NotFound(new { message = $"{id} numaralı sefer bulunamadı." });

            // Yetkili ne başka firmanın seferini değiştirebilir ne de kendi seferini başka firmaya aktarabilir
            if (!await FirmayiYonetebilirAsync(sefer.FirmaId) || !await FirmayiYonetebilirAsync(dto.FirmaId))
                return FirmaYetkisiYok();

            var hata = await SeferDogrulaAsync(dto, yeniSefer: false);
            if (hata != null) return BadRequest(new { message = hata });

            bool guzergahDegisti = dto.FirmaId != sefer.FirmaId || dto.OtobusId != sefer.OtobusId ||
                                   dto.KalkisSehirId != sefer.KalkisSehirId || dto.VarisSehirId != sefer.VarisSehirId;
            if (guzergahDegisti && await _context.Biletler.AnyAsync(b => b.SeferId == id && b.Durum == BiletDurumu.Aktif))
                return Conflict(new { message = "Satılmış bileti olan seferin firması, otobüsü ve güzergâhı değiştirilemez. Gerekirse seferi iptal edin." });

            // Sefer iptal edilirse biletleri de iptal edilip ödemeleri iade edilir; hepsi tek transaction'da
            await using var transaction = await _context.Database.BeginTransactionAsync();
            if (dto.Durum == SeferDurumu.Iptal && sefer.Durum != SeferDurumu.Iptal)
                await _biletIptalServisi.SeferinBiletleriniIptalEtAsync(id);

            sefer.FirmaId = dto.FirmaId;
            sefer.OtobusId = dto.OtobusId;
            sefer.KalkisSehirId = dto.KalkisSehirId;
            sefer.VarisSehirId = dto.VarisSehirId;
            sefer.KalkisZamani = YerelSaat(dto.KalkisZamani);
            sefer.TahminiVarisZamani = YerelSaat(dto.TahminiVarisZamani);
            sefer.Fiyat = dto.Fiyat;
            sefer.Durum = dto.Durum;

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
            return NoContent();
        }

        [HttpDelete("{id}")]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = SeferYonetenler)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> DeleteSefer(int id)
        {
            var sefer = await _context.Seferler.FindAsync(id);
            if (sefer == null)
                return NotFound(new { message = $"{id} numaralı sefer bulunamadı." });

            if (!await FirmayiYonetebilirAsync(sefer.FirmaId)) return FirmaYetkisiYok();

            bool biletVarMi = await _context.Biletler.AnyAsync(b => b.SeferId == id);
            if (biletVarMi)
            {
                return Conflict(new { message = "Bu sefere ait satılmış veya rezerve bilet bulunduğu için sefer silinemez." });
            }

            _context.Seferler.Remove(sefer);
            await _context.SaveChangesAsync();
            return NoContent();
        }

        // Admin her firmayı yönetir. Yetkilinin firması token'dan değil, her istekte veritabanından okunur;
        // yönetici yetkiyi kaldırınca erişim hemen kesilir.
        private async Task<bool> FirmayiYonetebilirAsync(int? firmaId)
        {
            if (User.IsInRole(Roller.Admin)) return true;

            var kullaniciId = User.FindFirst(TokenServisi.IdClaim)?.Value;
            var yetkiliFirmaId = await _context.Users
                .Where(u => u.Id == kullaniciId)
                .Select(u => u.FirmaId)
                .FirstOrDefaultAsync();
            return yetkiliFirmaId != null && yetkiliFirmaId == firmaId;
        }

        private ObjectResult FirmaYetkisiYok() =>
            StatusCode(StatusCodes.Status403Forbidden, new { message = "Yalnızca kendi firmanızın seferlerini yönetebilirsiniz." });

        // Saatler saat dilimi olmadan, Türkiye saatiyle tutulur; istek "Z" ile (UTC) gelirse yerel saate çevrilir
        private static DateTime YerelSaat(DateTime zaman) =>
            DateTime.SpecifyKind(zaman.Kind == DateTimeKind.Utc ? zaman.ToLocalTime() : zaman, DateTimeKind.Unspecified);

        private async Task<string?> SeferDogrulaAsync(SeferCreateDto dto, bool yeniSefer)
        {
            if (dto.KalkisSehirId == dto.VarisSehirId)
                return "Kalkış ve varış şehirleri aynı olamaz.";

            if (YerelSaat(dto.TahminiVarisZamani) <= YerelSaat(dto.KalkisZamani))
                return "Tahmini varış zamanı kalkış zamanından sonra olmalıdır.";

            if (yeniSefer && YerelSaat(dto.KalkisZamani) < DateTime.Now)
                return "Geçmiş bir tarihe sefer tanımlanamaz.";

            if (await _context.Sehirler.CountAsync(s => s.Id == dto.KalkisSehirId || s.Id == dto.VarisSehirId) < 2)
                return "Belirtilen kalkış ya da varış şehri bulunamadı.";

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
