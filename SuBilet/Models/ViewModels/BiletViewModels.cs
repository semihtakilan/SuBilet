using SuBilet.Servisler;

namespace SuBilet.Models.ViewModels;

public enum BiletGrubu
{
    Aktif,
    Gecmis,
    Iptal
}

// Bilet onay ve Biletlerim sayfalarında bir biletin (bir yolcunun) bilgileri
public class BiletSatiri
{
    public int Id { get; set; }
    public int OdemeId { get; set; }
    public string PnrKodu { get; set; } = string.Empty;
    public int KoltukNo { get; set; }
    public string YolcuAd { get; set; } = string.Empty;
    public string YolcuSoyad { get; set; } = string.Empty;
    public Cinsiyet Cinsiyet { get; set; }
    public decimal Ucret { get; set; }
    public BiletDurumu Durum { get; set; }
    public DateTime SatisTarihi { get; set; }

    public string FirmaAdi { get; set; } = string.Empty;
    public string KalkisYeri { get; set; } = string.Empty;
    public string VarisYeri { get; set; } = string.Empty;
    public DateTime KalkisZamani { get; set; }
    public DateTime VarisZamani { get; set; }
    public SeferDurumu SeferDurumu { get; set; }

    public string YolcuAdSoyad => $"{YolcuAd} {YolcuSoyad}";

    public bool IptalEdilebilir(DateTime simdi) =>
        BiletIptalServisi.IptalEdilebilir(Durum, SeferDurumu, KalkisZamani, simdi);

    // İptal edilen bilet ya da iptal edilen seferin bileti "İptal"; kalkışı geçmiş bilet "Geçmiş"
    public BiletGrubu Grup(DateTime simdi) =>
        Durum == BiletDurumu.Iptal || SeferDurumu == SeferDurumu.Iptal ? BiletGrubu.Iptal
        : KalkisZamani <= simdi || SeferDurumu == SeferDurumu.Tamamlandi ? BiletGrubu.Gecmis
        : BiletGrubu.Aktif;
}

// Ödemeden sonra gösterilen bilet onay sayfası
public class BiletOnayViewModel
{
    public int OdemeId { get; set; }
    public decimal ToplamTutar { get; set; }
    public string KartSonDortHane { get; set; } = string.Empty;
    public DateTime OdemeTarihi { get; set; }
    public OdemeDurumu OdemeDurumu { get; set; }
    public List<BiletSatiri> Biletler { get; set; } = new();

    // Bir ödemedeki biletlerin hepsi aynı sefere aittir
    public BiletSatiri Sefer => Biletler[0];
}

public class BiletlerimViewModel
{
    public BiletGrubu SeciliSekme { get; set; }
    public List<BiletSatiri> Aktif { get; set; } = new();
    public List<BiletSatiri> Gecmis { get; set; } = new();
    public List<BiletSatiri> Iptal { get; set; } = new();

    public List<BiletSatiri> SeciliBiletler => SeciliSekme switch
    {
        BiletGrubu.Gecmis => Gecmis,
        BiletGrubu.Iptal => Iptal,
        _ => Aktif
    };
}
