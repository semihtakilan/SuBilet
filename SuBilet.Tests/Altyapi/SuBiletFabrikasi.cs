using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SuBilet.Data;

namespace SuBilet.Tests.Altyapi;

// Uygulamanın tamamını (HTTP isteği → controller → servis → PostgreSQL) bellekte çalıştırır.
// Her test çalıştırması kendine ait geçici bir veritabanı açar (subilet_test_...), migration'ları
// uygular ve testler bitince siler. Geliştirme veritabanına dokunmaz.
//
// PostgreSQL sunucusu: SUBILET_TEST_DB ortam değişkeni (veritabanı adı yazılmaz), yoksa yerel sunucuya
// bilgisayarın kullanıcı adıyla bağlanılır (Mac'te Homebrew kurulumu böyledir). README > Testler.
public class SuBiletFabrikasi : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string YoneticiEposta = "admin@subilet.com";
    public const string YoneticiSifre = "Test.Yonetici2026";

    public string BaglantiDizesi { get; }

    public SuBiletFabrikasi()
    {
        var sunucu = Environment.GetEnvironmentVariable("SUBILET_TEST_DB")
                     ?? $"Host=localhost;Port=5432;Username={Environment.UserName}";
        BaglantiDizesi = new NpgsqlConnectionStringBuilder(sunucu)
        {
            Database = "subilet_test_" + Guid.NewGuid().ToString("N")[..8]
        }.ConnectionString;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Development değil: User Secrets'taki geliştirme bağlantısı okunmaz, özel hata sayfaları açıktır
        builder.UseEnvironment("Test");
        builder.UseSetting("ConnectionStrings:SuBiletDb", BaglantiDizesi);
        builder.UseSetting("VarsayilanYonetici:Sifre", YoneticiSifre);
        builder.UseSetting("Jwt:Anahtar", "testler-icin-sabit-anahtar-en-az-32-karakter-0123456789");
        builder.UseSetting("Serilog:MinimumLevel:Default", "Warning");
        builder.UseSetting("Serilog:WriteTo:1:Args:path",
            Path.Combine(Path.GetTempPath(), "subilet-test-loglari", "test-.log"));
    }

    public AppDbContext YeniBaglam() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(BaglantiDizesi).Options);

    // Uygulamanın kendi servislerini (ör. BiletIptalServisi) kullanmak için
    public IServiceScope Kapsam() => Services.CreateScope();

    public async Task InitializeAsync()
    {
        // Uygulama açılışta rolleri ve yöneticiyi yazar; tablolar ondan önce hazır olmalı
        await using var db = YeniBaglam();
        await db.Database.MigrateAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        NpgsqlConnection.ClearAllPools();
        await using var db = YeniBaglam();
        await db.Database.EnsureDeletedAsync();
    }
}

// Bütün testler aynı uygulamayı ve veritabanını paylaşır; her test kendi seferini ve kullanıcısını açar.
[CollectionDefinition(Ad)]
public class UygulamaKoleksiyonu : ICollectionFixture<SuBiletFabrikasi>
{
    public const string Ad = "Uygulama";
}
