using SuBilet.Models;

namespace SuBilet.Servisler;

// Otobüs formunun yönetim paneli ve firma panelinde ortak kuralları
public static class OtobusKurallari
{
    // Plaka hep aynı biçimde saklansın diye kırpılıp büyük harfe çevrilir.
    // ToUpperInvariant: uygulama Türkçe çalıştığı için ToUpper "i" harfini "İ" yapardı.
    public static string PlakaDuzenle(string? plaka) => (plaka ?? "").Trim().ToUpperInvariant();

    // Formdan yalnızca tanımlı özellikler kabul edilir
    public static List<string> OzellikleriAyikla(List<string>? secilenler) =>
        (secilenler ?? new List<string>())
            .Where(o => Otobus.OzellikSecenekleri.Contains(o))
            .Distinct()
            .ToList();
}
