using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SuBilet.Migrations
{
    // Yalnızca veri düzeltmesi, şema değişmez. Bu sürümden önce iptal edilen seferlerin biletleri Aktif,
    // ödemeleri Başarılı kalıyordu (satış raporunda ciro olarak görünüyordu). Artık sefer iptal edilince
    // BiletIptalServisi.SeferinBiletleriniIptalEtAsync bunu yapıyor; eski kayıtlar burada aynı kurala getirilir.
    // Enum değerleri: SeferDurumu.Iptal = 1, BiletDurumu Aktif = 0 / Iptal = 1, OdemeDurumu Basarili = 0 / Iade = 1.
    public partial class IptalSeferlerinBiletleriIade : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE "Biletler" AS b
                SET "Durum" = 1
                FROM "Seferler" AS s
                WHERE b."SeferId" = s."Id" AND s."Durum" = 1 AND b."Durum" = 0;
                """);

            migrationBuilder.Sql("""
                UPDATE "Odemeler" AS o
                SET "Durum" = 1
                WHERE o."Durum" = 0
                  AND EXISTS (SELECT 1 FROM "Biletler" AS b WHERE b."OdemeId" = o."Id")
                  AND NOT EXISTS (SELECT 1 FROM "Biletler" AS b WHERE b."OdemeId" = o."Id" AND b."Durum" = 0);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Geri alınmaz: hangi biletin yolcu, hangisinin sefer iptaliyle iptal olduğu ayırt edilemez
        }
    }
}
