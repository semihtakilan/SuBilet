using System.ComponentModel.DataAnnotations;
using SuBilet.Dogrulama;

namespace SuBilet.DTOs
{
    public class FirmaDto
    {
        public int Id { get; set; }
        public string Ad { get; set; } = string.Empty;
        public string? LogoUrl { get; set; }
        public string Telefon { get; set; } = string.Empty;
        public string Eposta { get; set; } = string.Empty;
        public bool AktifMi { get; set; }
    }

    // POST ve PUT /api/firmalar isteği; kurallar Firma varlığıyla aynı
    public class FirmaKayitDto
    {
        [Required(ErrorMessage = "Firma adı zorunludur.")]
        [StringLength(100, ErrorMessage = "Firma adı en fazla 100 karakter olabilir.")]
        public string Ad { get; set; } = string.Empty;

        [StringLength(300)]
        [Url(ErrorMessage = "Geçerli bir adres girin (https://...).")]
        public string? LogoUrl { get; set; }

        [Required(ErrorMessage = "Telefon zorunludur.")]
        [StringLength(20)]
        [TelefonNo(ErrorMessage = "Geçerli bir telefon numarası girin (0212 555 01 01 ya da 444 01 01).")]
        public string Telefon { get; set; } = string.Empty;

        [Required(ErrorMessage = "E-posta zorunludur.")]
        [StringLength(100)]
        [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi girin.")]
        public string Eposta { get; set; } = string.Empty;

        public bool AktifMi { get; set; } = true;
    }
}
