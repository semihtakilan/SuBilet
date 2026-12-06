using System.ComponentModel.DataAnnotations;

namespace SuBilet.Models.ViewModels;

public class PnrSorgulaViewModel
{
    [Required(ErrorMessage = "PNR kodu zorunludur.")]
    [StringLength(8, MinimumLength = 4, ErrorMessage = "PNR kodu 4 ile 8 karakter arasında olmalıdır.")]
    [Display(Name = "PNR Kodu")]
    public string PnrKodu { get; set; } = "";

    [Required(ErrorMessage = "Yolcu soyadı zorunludur.")]
    [StringLength(50)]
    [Display(Name = "Yolcu Soyadı")]
    public string YolcuSoyad { get; set; } = "";

    public bool Sorgulandi { get; set; }
    public BiletSatiri? Bilet { get; set; }
}