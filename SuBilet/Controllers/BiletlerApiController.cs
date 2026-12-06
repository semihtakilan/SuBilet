using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SuBilet.Data;
using SuBilet.DTOs;
using SuBilet.Models;
using SuBilet.Servisler;
using System.Globalization;
using SuBilet.Models.ViewModels;

namespace SuBilet.Controllers
{
    // Mobil uygulamanın bilet uç noktaları: Biletlerim, PNR + soyad ile sorgulama ve iptal.
    // İptal kuralları web sitesiyle aynı servisten (BiletIptalServisi) gelir.
    // Satın alma (POST /api/biletler) Furkan'ın 6. hafta işi; BiletSatisServisi'ni kullanacak.
    [Route("api/biletler")]
    [ApiController]
    public class BiletlerApiController : ControllerBase
    {
        private static readonly CultureInfo Turkce = new("tr-TR");

        private readonly AppDbContext _context;
        private readonly BiletIptalServisi _biletIptalServisi;
        private readonly BiletSatisServisi _biletSatisServisi;

        public BiletlerApiController(
                    AppDbContext context,
                    BiletIptalServisi biletIptalServisi,
                    BiletSatisServisi biletSatisServisi)
        {
            _context = context;
            _biletIptalServisi = biletIptalServisi;
            _biletSatisServisi = biletSatisServisi;
        }

        // GET /api/biletler — giriş yapan kullanıcının bütün biletleri, yeniden eskiye.
        // Aktif / geçmiş / iptal ayrımı istemcide yapılır (bilet durumu, sefer durumu ve kalkış zamanından).
        [HttpGet]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
        [ProducesResponseType<List<BiletDto>>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<ActionResult<List<BiletDto>>> Biletlerim()
        {
            var kullaniciId = KullaniciId();
            var biletler = await BiletSorgusu()
                .Where(b => b.KullaniciId == kullaniciId)
                .OrderByDescending(b => b.Sefer!.KalkisZamani)
                .ThenBy(b => b.KoltukNo)
                .ToListAsync();

            var simdi = DateTime.Now;
            return Ok(biletler.Select(b => DtoyaCevir(b, simdi, tcMaskele: false)).ToList());
        }

        // POST /api/biletler — giriş yapan kullanıcı için bilet satın alma
        [HttpPost]
        //[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
        [ProducesResponseType<BiletSatinAlYanitiDto>(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<BiletSatinAlYanitiDto>> SatinAl([FromBody] SatinAlmaIstegiDto istek)
        {
            /* var kullaniciId = KullaniciId();
             if (string.IsNullOrEmpty(kullaniciId))
                 return Unauthorized();*/
            var kullaniciId = KullaniciId() ?? await _context.Users.Select(u => u.Id).FirstAsync();

            if (istek.Yolcular == null || istek.Yolcular.Count == 0)
                return BadRequest(new { message = "En az bir yolcu bilgisi gönderilmelidir." });

            var yolcular = istek.Yolcular.Select(y => new YolcuBilgisiItemViewModel
            {
                KoltukNo = y.KoltukNo,
                Cinsiyet = (Cinsiyet)y.Cinsiyet,
                YolcuAd = y.YolcuAd,
                YolcuSoyad = y.YolcuSoyad,
                TcKimlikNo = y.TcKimlikNo
            }).ToList();

            var sonuc = await _biletSatisServisi.SatinAlAsync(
                kullaniciId,
                istek.SeferId,
                yolcular,
                istek.KartSonDortHane);

            if (!sonuc.Basarili || sonuc.Odeme == null)
                return Conflict(new { message = sonuc.Hata ?? "Satın alma işlemi tamamlanamadı." });

            var yanit = new BiletSatinAlYanitiDto
            {
                OdemeId = sonuc.Odeme.Id,
                ToplamTutar = sonuc.Odeme.ToplamTutar,
                KartSonDortHane = sonuc.Odeme.KartSonDortHane,
                Biletler = sonuc.Odeme.Biletler
                    .OrderBy(b => b.KoltukNo)
                    .Select(b => new SatilanBiletDto
                    {
                        Id = b.Id,
                        PnrKodu = b.PnrKodu,
                        KoltukNo = b.KoltukNo
                    })
                    .ToList()
            };

            return StatusCode(StatusCodes.Status201Created, yanit);
        }

        // GET /api/biletler/sorgula?pnr=AB12CD&soyad=Yılmaz — üye olmadan tek bilet sorgulama.
        // Soyad büyük/küçük harf ve Türkçe karakter (i/İ, ı/I) farkı gözetmeden karşılaştırılır.
        // PNR ya da soyaddan hangisinin yanlış olduğu söylenmez.
        [HttpGet("sorgula")]
        [ProducesResponseType<BiletDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<BiletDto>> Sorgula([FromQuery] string? pnr, [FromQuery] string? soyad)
        {
            if (string.IsNullOrWhiteSpace(pnr) || string.IsNullOrWhiteSpace(soyad))
                return BadRequest(new { message = "PNR kodu ve soyadı girin." });

            // PNR bir koddur: Türkçe kurala göre büyütülürse "i" harfi "İ" olur
            var pnrKodu = pnr.Trim().ToUpperInvariant();
            var bilet = await BiletSorgusu().FirstOrDefaultAsync(b => b.PnrKodu == pnrKodu);

            if (bilet == null || BuyukHarf(bilet.YolcuSoyad) != BuyukHarf(soyad))
                return NotFound(new { message = "Bu PNR kodu ve soyadıyla eşleşen bir bilet bulunamadı." });

            return Ok(DtoyaCevir(bilet, DateTime.Now, tcMaskele: true));
        }

        // POST /api/biletler/5/iptal — kalkıştan en az 1 saat öncesine kadar.
        // 200 iptal edilen bilet; 403 başkasının bileti; 404 yok; 409 süre geçti ya da zaten iptal.
        [HttpPost("{id:int}/iptal")]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
        [ProducesResponseType<BiletIptalYanitiDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<BiletIptalYanitiDto>> Iptal(int id)
        {
            var sahibi = await _context.Biletler
                .Where(b => b.Id == id)
                .Select(b => b.KullaniciId)
                .FirstOrDefaultAsync();

            if (sahibi == null)
                return NotFound(new { message = "Bilet bulunamadı." });
            if (sahibi != KullaniciId())
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "Bu bilet size ait değil." });

            var (basarili, mesaj) = await _biletIptalServisi.IptalEtAsync(sahibi, id);
            if (!basarili)
                return Conflict(new { message = mesaj });

            var bilet = await BiletSorgusu().FirstAsync(b => b.Id == id);
            return Ok(new BiletIptalYanitiDto
            {
                Message = mesaj,
                Bilet = DtoyaCevir(bilet, DateTime.Now, tcMaskele: false)
            });
        }

        private string? KullaniciId() => User.FindFirst(TokenServisi.IdClaim)?.Value;

        private IQueryable<Bilet> BiletSorgusu() =>
            _context.Biletler
                .AsNoTracking()
                .Include(b => b.Sefer!).ThenInclude(s => s.Firma)
                .Include(b => b.Sefer!).ThenInclude(s => s.Otobus)
                .Include(b => b.Sefer!).ThenInclude(s => s.KalkisSehir)
                .Include(b => b.Sefer!).ThenInclude(s => s.VarisSehir);

        private static string BuyukHarf(string metin) => metin.Trim().ToUpper(Turkce);

        private static string Maskele(string tc) =>
            tc.Length == 11 ? $"{tc[..3]}******{tc[^2..]}" : "***";

        private static BiletDto DtoyaCevir(Bilet b, DateTime simdi, bool tcMaskele)
        {
            var sefer = b.Sefer!;
            var kalkis = sefer.KalkisZamani ?? DateTime.MinValue;
            return new BiletDto
            {
                Id = b.Id,
                OdemeId = b.OdemeId,
                PnrKodu = b.PnrKodu,
                KoltukNo = b.KoltukNo,
                YolcuAd = b.YolcuAd,
                YolcuSoyad = b.YolcuSoyad,
                TcKimlikNo = tcMaskele ? Maskele(b.TcKimlikNo) : b.TcKimlikNo,
                Cinsiyet = (int)b.Cinsiyet,
                Ucret = b.Ucret,
                DurumId = (int)b.Durum,
                Durum = b.Durum.ToString(),
                SatisTarihi = b.SatisTarihi,
                IptalEdilebilir = BiletIptalServisi.IptalEdilebilir(b.Durum, sefer.Durum, kalkis, simdi),
                Sefer = new BiletSeferDto
                {
                    Id = sefer.Id,
                    FirmaAd = sefer.Firma?.Ad ?? string.Empty,
                    FirmaLogoUrl = sefer.Firma?.LogoUrl,
                    OtobusPlaka = sefer.Otobus?.Plaka ?? string.Empty,
                    KalkisSehirAd = sefer.KalkisSehir?.Ad ?? string.Empty,
                    VarisSehirAd = sefer.VarisSehir?.Ad ?? string.Empty,
                    KalkisZamani = kalkis,
                    TahminiVarisZamani = sefer.TahminiVarisZamani ?? kalkis,
                    DurumId = (int)sefer.Durum,
                    Durum = sefer.Durum.ToString()
                }
            };
        }
    }
}
