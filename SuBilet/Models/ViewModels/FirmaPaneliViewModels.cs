namespace SuBilet.Models.ViewModels;

// Firma panelinde bir seferin doluluk bilgisi
public class SeferDolulukSatiri
{
    public int Id { get; set; }
    public string KalkisYeri { get; set; } = string.Empty;
    public string VarisYeri { get; set; } = string.Empty;
    public DateTime KalkisZamani { get; set; }
    public DateTime VarisZamani { get; set; }
    public string Plaka { get; set; } = string.Empty;
    public int KoltukSayisi { get; set; }
    public decimal Fiyat { get; set; }
    public SeferDurumu Durum { get; set; }
    public int SatilanKoltuk { get; set; }
    public decimal Ciro { get; set; }

    // İptal edilmiş olanlar dahil hiç bilet satılmadıysa sefer silinebilir
    public bool BiletVarMi { get; set; }

    public int BosKoltuk => Math.Max(KoltukSayisi - SatilanKoltuk, 0);
    public int DolulukYuzdesi => KoltukSayisi == 0 ? 0 : (int)Math.Round(100.0 * SatilanKoltuk / KoltukSayisi);
}

public class FirmaPanelViewModel
{
    public int OtobusSayisi { get; set; }
    public int YaklasanSeferSayisi { get; set; }
    public int AktifBiletSayisi { get; set; }
    public decimal YaklasanCiro { get; set; }
    public List<SeferDolulukSatiri> YaklasanSeferler { get; set; } = new();
}

public class FirmaSeferListesiViewModel
{
    public bool Gecmis { get; set; }
    public List<SeferDolulukSatiri> Seferler { get; set; } = new();
}

// Sefer bazında yolcu ve doluluk listesi
public class SeferYolculariViewModel
{
    public SeferDolulukSatiri Sefer { get; set; } = new();
    public KoltukDuzeni KoltukDuzeni { get; set; }
    public List<SeferYolcuSatiri> Yolcular { get; set; } = new();
    public int IptalEdilenBilet { get; set; }

    public int ErkekSayisi => Yolcular.Count(y => y.Cinsiyet == Cinsiyet.Erkek);
    public int KadinSayisi => Yolcular.Count(y => y.Cinsiyet == Cinsiyet.Kadin);
}

public class SeferYolcuSatiri
{
    public int KoltukNo { get; set; }
    public string AdSoyad { get; set; } = string.Empty;
    public Cinsiyet Cinsiyet { get; set; }
    public string TcKimlikNo { get; set; } = string.Empty;
    public string PnrKodu { get; set; } = string.Empty;
    public decimal Ucret { get; set; }
    public DateTime SatisTarihi { get; set; }

    // Listede T.C. kimlik numarasının yalnızca ilk 3 ve son 2 hanesi görünür
    public string MaskeliTcKimlikNo =>
        TcKimlikNo.Length == 11 ? $"{TcKimlikNo[..3]}******{TcKimlikNo[^2..]}" : TcKimlikNo;
}
