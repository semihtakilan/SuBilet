using System.Globalization;

namespace SuBilet.Servisler;

// Ad karşılaştırma ve sıralama kuralları; yönetim paneli ve API aynı kuralı kullanır.
public static class TurkceMetin
{
    // Sıralamada Ç, Ş, İ gibi harfler alfabedeki yerine gelir
    public static readonly StringComparer Sirali = StringComparer.Create(new CultureInfo("tr-TR"), ignoreCase: false);

    // "metro turizm" ile "Metro Turizm" aynı sayılır
    public static readonly StringComparer BuyukKucukDuyarsiz = StringComparer.Create(new CultureInfo("tr-TR"), ignoreCase: true);

    // Büyük/küçük harf ve Türkçe karakter farkı gözetilmez:
    // "IZMIR", "izmir" ve "İzmir" aynı; "usak" Uşak'ı, "cankiri" Çankırı'yı bulur.
    public static string Sadelestir(string metin)
    {
        return string.Concat(metin.Select(harf => harf switch
        {
            'ç' or 'Ç' => 'c',
            'ğ' or 'Ğ' => 'g',
            'ı' or 'I' or 'İ' => 'i',
            'ö' or 'Ö' => 'o',
            'ş' or 'Ş' => 's',
            'ü' or 'Ü' => 'u',
            _ => char.ToLowerInvariant(harf)
        }));
    }
}
