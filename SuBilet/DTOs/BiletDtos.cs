using System.ComponentModel.DataAnnotations;
using SuBilet.Dogrulama;
using SuBilet.Models.ViewModels;

namespace SuBilet.DTOs
{
    // POST /api/biletler isteği. Kurallar web'deki yolcu bilgileri formuyla aynıdır;
    // koltuk, cinsiyet ve yan koltuk kontrolleri BiletSatisServisi'nde yapılır.
    public class SatinAlmaIstegiDto
    {
        [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir sefer seçin.")]
        public int SeferId { get; set; }

        [Required(ErrorMessage = "Kartın son 4 hanesi zorunludur.")]
        [RegularExpression(@"^\d{4}$", ErrorMessage = "Kartın son 4 hanesi 4 rakamdan oluşmalıdır.")]
        public string KartSonDortHane { get; set; } = string.Empty;

        // Henüz kaydedilmiyor; web'de de iletişim bilgisi tutan bir alan yok
        [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi girin.")]
        [StringLength(100)]
        public string? IletisimEposta { get; set; }

        [StringLength(20)]
        public string? IletisimTelefon { get; set; }

        [Required(ErrorMessage = "En az bir yolcu bilgisi gönderilmelidir.")]
        [MinLength(1, ErrorMessage = "En az bir yolcu bilgisi gönderilmelidir.")]
        [MaxLength(KoltukSecimViewModel.EnFazlaKoltuk, ErrorMessage = "Tek seferde en fazla 5 koltuk alınabilir.")]
        public List<YolcuIstegiDto> Yolcular { get; set; } = new();
    }

    public class YolcuIstegiDto
    {
        [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir koltuk numarası girin.")]
        public int KoltukNo { get; set; }

        // 1 erkek, 2 kadın
        [Range(1, 2, ErrorMessage = "Cinsiyet 1 (erkek) ya da 2 (kadın) olmalıdır.")]
        public int Cinsiyet { get; set; }

        [Required(ErrorMessage = "Yolcu adı zorunludur.")]
        [StringLength(50, MinimumLength = 2, ErrorMessage = "Ad 2 ile 50 karakter arasında olmalıdır.")]
        [RegularExpression(@"^[a-zA-ZçÇğĞıİöÖşŞüÜ\s]+$", ErrorMessage = "Ad yalnızca harflerden oluşmalıdır.")]
        public string YolcuAd { get; set; } = string.Empty;

        [Required(ErrorMessage = "Yolcu soyadı zorunludur.")]
        [StringLength(50, MinimumLength = 2, ErrorMessage = "Soyad 2 ile 50 karakter arasında olmalıdır.")]
        [RegularExpression(@"^[a-zA-ZçÇğĞıİöÖşŞüÜ\s]+$", ErrorMessage = "Soyad yalnızca harflerden oluşmalıdır.")]
        public string YolcuSoyad { get; set; } = string.Empty;

        [Required(ErrorMessage = "T.C. kimlik no zorunludur.")]
        [StringLength(11, MinimumLength = 11, ErrorMessage = "T.C. kimlik no 11 haneli olmalıdır.")]
        [TcKimlikNo]
        public string TcKimlikNo { get; set; } = string.Empty;
    }

    public class BiletSatinAlYanitiDto
    {
        public int OdemeId { get; set; }
        public decimal ToplamTutar { get; set; }
        public string KartSonDortHane { get; set; } = string.Empty;
        public List<SatilanBiletDto> Biletler { get; set; } = new();
    }

    public class SatilanBiletDto
    {
        public int Id { get; set; }
        public string PnrKodu { get; set; } = string.Empty;
        public int KoltukNo { get; set; }
    }

    // Mobil "Biletlerim", PNR sorgulama ve iptal cevaplarındaki bilet.
    // Enum'lar web API'nin geri kalanı gibi sayı + metin olarak döner (cinsiyet: 1 erkek, 2 kadın).
    public class BiletDto
    {
        public int Id { get; set; }
        public int OdemeId { get; set; }
        public string PnrKodu { get; set; } = string.Empty;
        public int KoltukNo { get; set; }
        public string YolcuAd { get; set; } = string.Empty;
        public string YolcuSoyad { get; set; } = string.Empty;

        // PNR sorgulamasında (giriş yapılmadan) maskeli döner: 123******45
        public string TcKimlikNo { get; set; } = string.Empty;
        public int Cinsiyet { get; set; }
        public decimal Ucret { get; set; }
        public int DurumId { get; set; }
        public string Durum { get; set; } = string.Empty;
        public DateTime SatisTarihi { get; set; }

        // Sunucunun iptal kuralına göre (kalkışa en az 1 saat); düğmeyi göstermek için
        public bool IptalEdilebilir { get; set; }
        public BiletSeferDto Sefer { get; set; } = new();
    }

    public class BiletSeferDto
    {
        public int Id { get; set; }
        public string FirmaAd { get; set; } = string.Empty;
        public string? FirmaLogoUrl { get; set; }
        public string OtobusPlaka { get; set; } = string.Empty;
        public string KalkisSehirAd { get; set; } = string.Empty;
        public string VarisSehirAd { get; set; } = string.Empty;
        public DateTime KalkisZamani { get; set; }
        public DateTime TahminiVarisZamani { get; set; }
        public int DurumId { get; set; }
        public string Durum { get; set; } = string.Empty;
    }
}

namespace SuBilet.DTOs
{
    public class BiletIptalYanitiDto
    {
        public string Message { get; set; } = string.Empty;
        public BiletDto Bilet { get; set; } = new();
    }
}
