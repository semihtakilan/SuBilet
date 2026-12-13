using System.ComponentModel.DataAnnotations;
using SuBilet.Dogrulama;

namespace SuBilet.Models.ViewModels;

public class ProfilViewModel
{
    public ProfilBilgiFormu Bilgi { get; set; } = new();
    public SifreDegistirFormu Sifre { get; set; } = new();
}

// Kurallar kayıt formuyla (KayitViewModel) aynıdır
public class ProfilBilgiFormu
{
    [Required(ErrorMessage = "Ad zorunludur.")]
    [StringLength(50, MinimumLength = 2, ErrorMessage = "Ad 2-50 karakter olmalıdır.")]
    [Display(Name = "Ad")]
    public string Ad { get; set; } = "";

    [Required(ErrorMessage = "Soyad zorunludur.")]
    [StringLength(50, MinimumLength = 2, ErrorMessage = "Soyad 2-50 karakter olmalıdır.")]
    [Display(Name = "Soyad")]
    public string Soyad { get; set; } = "";

    [Required(ErrorMessage = "E-posta zorunludur.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi girin.")]
    [StringLength(100)]
    [Display(Name = "E-posta")]
    public string Eposta { get; set; } = "";

    [Required(ErrorMessage = "Cep telefonu zorunludur.")]
    [TelefonNo(SadeceCep = true, ErrorMessage = "Geçerli bir cep telefonu girin (05XX XXX XX XX).")]
    [Display(Name = "Cep Telefonu")]
    public string Telefon { get; set; } = "";
}

public class SifreDegistirFormu
{
    [Required(ErrorMessage = "Mevcut şifreniz zorunludur.")]
    [DataType(DataType.Password)]
    [Display(Name = "Mevcut Şifre")]
    public string MevcutSifre { get; set; } = "";

    [Required(ErrorMessage = "Yeni şifre zorunludur.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Şifre en az 8 karakter olmalıdır.")]
    [DataType(DataType.Password)]
    [Display(Name = "Yeni Şifre")]
    public string YeniSifre { get; set; } = "";

    [Required(ErrorMessage = "Yeni şifre tekrarı zorunludur.")]
    [DataType(DataType.Password)]
    [Compare(nameof(YeniSifre), ErrorMessage = "Yeni şifreler birbiriyle eşleşmiyor.")]
    [Display(Name = "Yeni Şifre (Tekrar)")]
    public string YeniSifreTekrar { get; set; } = "";
}