using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SuBilet.Models;
using SuBilet.Models.ViewModels;

namespace SuBilet.Servisler;

public class BiletPdfServisi
{
    public byte[] Olustur(BiletSatiri bilet)
    {
        var qrBytes = QrKodUret(bilet);

        var belge = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A5.Landscape());
                page.Margin(24);
                page.PageColor(Colors.White);
                // Windows/Linux ortamlarında Türkçe karakterlerin (ş, ğ, ü, ö, ç, İ) sorunsuz çıkması için:
                page.DefaultTextStyle(x => x.FontSize(10));

                // Üst Başlık (Marka & PNR)
                page.Header().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).PaddingBottom(10).Row(row =>
                {
                    row.RelativeItem().Column(col =>
                    {
                        col.Item().Text("ŞuBilet").FontSize(20).Bold().FontColor(Colors.Blue.Darken3);
                        col.Item().Text("Şehirlerarası Otobüs Yolcu Bileti").FontSize(9).FontColor(Colors.Grey.Darken1);
                    });

                    row.ConstantItem(140).AlignRight().Column(col =>
                    {
                        col.Item().AlignRight().Text("PNR KODU").FontSize(8).FontColor(Colors.Grey.Darken1);
                        col.Item().AlignRight().Text(bilet.PnrKodu).FontSize(16).Bold().FontColor(Colors.Blue.Darken3);
                    });
                });

                // Orta Gövde (Sefer, Yolcu Bilgileri & QR Kod)
                page.Content().PaddingVertical(14).Row(row =>
                {
                    // Sol Taraf: Sefer & Yolcu Detayları
                    row.RelativeItem().PaddingRight(16).Column(col =>
                    {
                        col.Spacing(10);

                        // Güzergah Kutusu
                        col.Item().Background(Colors.Grey.Lighten4).Padding(10).Row(r =>
                        {
                            r.RelativeItem().Column(c =>
                            {
                                c.Item().Text("KALKIŞ").FontSize(8).FontColor(Colors.Grey.Darken1);
                                c.Item().Text(bilet.KalkisYeri).FontSize(13).Bold();
                                c.Item().Text(bilet.KalkisZamani.ToString("dd.MM.yyyy HH:mm")).FontSize(9);
                            });

                            r.ConstantItem(30).AlignCenter().AlignMiddle().Text("→").FontSize(16).Bold().FontColor(Colors.Blue.Darken2);

                            r.RelativeItem().AlignRight().Column(c =>
                            {
                                c.Item().AlignRight().Text("VARIŞ").FontSize(8).FontColor(Colors.Grey.Darken1);
                                c.Item().AlignRight().Text(bilet.VarisYeri).FontSize(13).Bold();
                                c.Item().AlignRight().Text(bilet.VarisZamani.ToString("dd.MM.yyyy HH:mm")).FontSize(9);
                            });
                        });

                        // Yolcu & Koltuk Bilgileri
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn();
                                columns.RelativeColumn();
                            });

                            table.Cell().PaddingBottom(6).Column(c =>
                            {
                                c.Item().Text("YOLCU ADI SOYADI").FontSize(8).FontColor(Colors.Grey.Darken1);
                                c.Item().Text(bilet.YolcuAdSoyad).FontSize(11).Bold();
                            });

                            table.Cell().PaddingBottom(6).Column(c =>
                            {
                                c.Item().Text("FİRMA").FontSize(8).FontColor(Colors.Grey.Darken1);
                                c.Item().Text(bilet.FirmaAdi).FontSize(11).Bold();
                            });

                            table.Cell().Column(c =>
                            {
                                c.Item().Text("KOLTUK / CİNSİYET").FontSize(8).FontColor(Colors.Grey.Darken1);
                                c.Item().Text($"Koltuk {bilet.KoltukNo} ({bilet.Cinsiyet.Ad()})").FontSize(10).Bold();
                            });

                            table.Cell().Column(c =>
                            {
                                c.Item().Text("ÜCRET / DURUM").FontSize(8).FontColor(Colors.Grey.Darken1);
                                var durumMetni = bilet.Durum == BiletDurumu.Iptal ? "İPTAL EDİLDİ"
                                    : bilet.SeferDurumu == SeferDurumu.Iptal ? "SEFER İPTAL"
                                    : "AKTİF";
                                c.Item().Text($"{bilet.Ucret:C2} · {durumMetni}").FontSize(10).Bold();
                            });
                        });
                    });

                    // Sağ Taraf: QR Kod Alanı
                    row.ConstantItem(120).Border(1).BorderColor(Colors.Grey.Lighten2).Padding(8).Column(col =>
                    {
                        col.Item().Image(qrBytes).FitWidth();
                        col.Item().PaddingTop(4).AlignCenter().Text(bilet.PnrKodu).FontSize(9).Bold();
                        col.Item().AlignCenter().Text("Biniş Kontrol Kodu").FontSize(7).FontColor(Colors.Grey.Darken1);
                    });
                });

                // Alt Bilgi
                page.Footer().BorderTop(1).BorderColor(Colors.Grey.Lighten2).PaddingTop(6).Row(row =>
                {
                    row.RelativeItem().Text($"Satış Tarihi: {bilet.SatisTarihi:dd.MM.yyyy HH:mm}").FontSize(8).FontColor(Colors.Grey.Darken1);
                    row.RelativeItem().AlignRight().Text("İyi yolculuklar dileriz · ŞuBilet").FontSize(8).FontColor(Colors.Grey.Darken1);
                });
            });
        });

        return belge.GeneratePdf();
    }

    private static byte[] QrKodUret(BiletSatiri bilet)
    {
        var qrIcerik = $"SUBILET|PNR:{bilet.PnrKodu}|YOLCU:{bilet.YolcuAdSoyad}|GUZERGAH:{bilet.KalkisYeri}-{bilet.VarisYeri}|TARIH:{bilet.KalkisZamani:dd.MM.yyyy HH:mm}|KOLTUK:{bilet.KoltukNo}";

        using var qrGenerator = new QRCodeGenerator();
        using var qrData = qrGenerator.CreateQrCode(qrIcerik, QRCodeGenerator.ECCLevel.Q);
        var pngQr = new PngByteQRCode(qrData);
        return pngQr.GetGraphic(10);
    }
}