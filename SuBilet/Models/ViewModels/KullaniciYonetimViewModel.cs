namespace SuBilet.Models.ViewModels;

public class KullaniciYonetimViewModel
{
    public string Id { get; set; } = string.Empty;
    public string AdSoyad { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Telefon { get; set; }
    public IList<string> Roller { get; set; } = new List<string>();
    public bool AdminMi => Roller.Contains("Admin");

    // Firma yetkilisinin bağlı olduğu firma; firma paneline yalnızca firması atanmış yetkili girer
    public int? FirmaId { get; set; }
    public string? FirmaAdi { get; set; }
    public bool FirmaYetkilisiMi => Roller.Contains(SuBilet.Models.Roller.FirmaYetkilisi);
}