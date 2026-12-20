namespace SuBilet.Models.ViewModels;

// Özel hata sayfasının içeriği (Views/Hata/Durum.cshtml)
public class HataViewModel
{
    public int DurumKodu { get; set; }
    public string Baslik { get; set; } = string.Empty;
    public string Aciklama { get; set; } = string.Empty;

    // Yalnızca sunucu hatalarında gösterilir; aynı kimlik log dosyasında da yazar
    public string? IstekKimligi { get; set; }

    public static HataViewModel Olustur(int durumKodu, string? istekKimligi = null)
    {
        var (baslik, aciklama) = durumKodu switch
        {
            400 => ("Geçersiz istek", "İstek işlenemedi. Formun süresi dolmuş olabilir; sayfayı yenileyip tekrar deneyin."),
            403 => ("Erişim engellendi", "Bu sayfayı görüntülemek için yetkiniz yok. Farklı bir hesapla giriş yapabilirsiniz."),
            404 => ("Sayfa bulunamadı", "Aradığınız sayfa taşınmış, silinmiş ya da hiç var olmamış olabilir. Adresi kontrol edin."),
            >= 500 => ("Bir hata oluştu", "İsteğiniz işlenirken beklenmeyen bir hata oluştu. Lütfen birkaç dakika sonra tekrar deneyin."),
            _ => ("Bir sorun oluştu", "İsteğiniz tamamlanamadı. Ana sayfadan devam edebilirsiniz.")
        };

        return new HataViewModel
        {
            DurumKodu = durumKodu,
            Baslik = baslik,
            Aciklama = aciklama,
            IstekKimligi = durumKodu >= 500 ? istekKimligi : null
        };
    }
}
