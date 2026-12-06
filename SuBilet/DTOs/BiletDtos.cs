namespace SuBilet.DTOs
{
    public class SatinAlmaIstegiDto
    {
        public int SeferId { get; set; }
        public string KartSonDortHane { get; set; } = string.Empty;
        public string? IletisimEposta { get; set; }
        public string? IletisimTelefon { get; set; }
        public List<YolcuIstegiDto> Yolcular { get; set; } = new();
    }

    public class YolcuIstegiDto
    {
        public int KoltukNo { get; set; }
        public int Cinsiyet { get; set; }
        public string YolcuAd { get; set; } = string.Empty;
        public string YolcuSoyad { get; set; } = string.Empty;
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
