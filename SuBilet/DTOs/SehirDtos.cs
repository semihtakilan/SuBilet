using System.ComponentModel.DataAnnotations;

namespace SuBilet.DTOs
{
    public class SehirDto
    {
        public int Id { get; set; }
        public string Ad { get; set; } = string.Empty;
        public int PlakaKodu { get; set; }
    }

    // POST ve PUT /api/sehirler isteği; kurallar Sehir varlığıyla aynı
    public class SehirKayitDto
    {
        [Required(ErrorMessage = "Şehir adı zorunludur.")]
        [StringLength(50, ErrorMessage = "Şehir adı en fazla 50 karakter olabilir.")]
        public string Ad { get; set; } = string.Empty;

        [Required(ErrorMessage = "Plaka kodu zorunludur.")]
        [Range(1, 81, ErrorMessage = "Plaka kodu 1 ile 81 arasında olmalıdır.")]
        public int? PlakaKodu { get; set; }
    }
}
