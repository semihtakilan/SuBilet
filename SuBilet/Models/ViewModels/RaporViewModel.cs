namespace SuBilet.Models.ViewModels;

// Yönetim panelindeki satış raporu. Satış sayıları satış tarihine, doluluk sefer kalkışına göredir.
public class RaporViewModel
{
    public DateOnly Baslangic { get; set; }
    public DateOnly Bitis { get; set; }

    // Aralıkta satılıp hâlâ geçerli olan biletler; ciro yalnızca bunlardan hesaplanır
    public int SatilanBilet { get; set; }
    public decimal Ciro { get; set; }

    // Aralıkta satılıp sonradan iptal edilen biletler
    public int IptalEdilenBilet { get; set; }
    public decimal IadeTutari { get; set; }

    public List<GunlukSatisSatiri> GunlukSatislar { get; set; } = new();
    public List<GuzergahSatisSatiri> Guzergahlar { get; set; } = new();
    public List<FirmaDolulukSatiri> FirmaDoluluklari { get; set; } = new();

    public int SeferSayisi => FirmaDoluluklari.Sum(f => f.SeferSayisi);
    public int KoltukSayisi => FirmaDoluluklari.Sum(f => f.KoltukSayisi);
    public int DoluKoltuk => FirmaDoluluklari.Sum(f => f.DoluKoltuk);
    public decimal DolulukYuzdesi => Yuzde(DoluKoltuk, KoltukSayisi);

    public static decimal Yuzde(int dolu, int toplam) =>
        toplam == 0 ? 0 : Math.Round(100m * dolu / toplam, 1);
}

public record GunlukSatisSatiri(DateOnly Gun, int BiletSayisi, decimal Ciro);

public record GuzergahSatisSatiri(string Kalkis, string Varis, int BiletSayisi, decimal Ciro)
{
    public string Ad => $"{Kalkis} → {Varis}";
}

public record FirmaDolulukSatiri(string FirmaAdi, int SeferSayisi, int KoltukSayisi, int DoluKoltuk)
{
    public decimal Yuzde => RaporViewModel.Yuzde(DoluKoltuk, KoltukSayisi);
}
