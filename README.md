# ŞuBilet – Çevrim İçi Otobüs Bileti Satış Portalı

BLM4581 Ağ Tabanlı Teknolojiler ve Uygulamaları dersi dönem projesi (2026–2027 Güz).

ŞuBilet, Türkiye genelindeki otobüs firmalarının seferlerini tek bir platformda toplayan bir bilet satış portalıdır. Kullanıcılar sefer arayıp karşılaştırabilir, koltuk seçip çevrim içi bilet satın alabilir. Yöneticiler şehir, firma, otobüs, sefer ve kullanıcıları yönetir; firma yetkilileri kendi firmalarının otobüs ve seferlerini yönetir.

## Ekip

| Ad Soyad | Lider olduğu haftalar |
|---|---|
| Semih TAKILAN | 1, 2, 3 |
| Furkan ERDEM | 4, 5, 6 |
| Kerim Mert Demir | 7, 8, 9 |

## Teknolojiler

- ASP.NET Core MVC (.NET 10 LTS)
- PostgreSQL + Entity Framework Core (Npgsql), Code-First migration
- ASP.NET Core Identity (giriş, roller)
- Bootstrap 5, jQuery Validation Unobtrusive
- Swashbuckle (Swagger UI)
- Chart.js (yönetici raporları)
- QuestPDF + QRCoder (PDF ve QR kodlu bilet)

## Kurulum (sıfırdan)

### 1. Gerekenleri kurun (bir kez)

- **.NET 10 SDK** – [dotnet.microsoft.com/download](https://dotnet.microsoft.com/download). Kontrol: `dotnet --version` 10 ile başlamalı.
- **PostgreSQL**
  - Mac: `brew install postgresql@17`
  - Windows: [postgresql.org/download](https://www.postgresql.org/download/) kurulum programı. Kurulumda `postgres` kullanıcısına bir şifre verin, portu 5432 bırakın.
- **EF Core aracı:** `dotnet tool install --global dotnet-ef`

### 2. PostgreSQL'i başlatın

- Mac: `brew services run postgresql@17` (bilgisayar her açıldığında; hep açık kalsın isterseniz `brew services start postgresql@17`)
- Windows: Servis olarak kendiliğinden çalışır.

### 3. Projeyi indirin

```bash
git clone https://github.com/semihtakilan/SuBilet.git
cd SuBilet/SuBilet
```

### 4. Gizli ayarları girin (User Secrets – depoya girmez)

Bağlantı dizesi:

```bash
# Mac (Homebrew): kullanıcı adı Mac kullanıcı adınızdır, şifre yoktur
dotnet user-secrets set "ConnectionStrings:SuBiletDb" "Host=localhost;Port=5432;Database=subilet;Username=MAC_KULLANICI_ADINIZ"

# Windows: kurulumda verdiğiniz postgres şifresi
dotnet user-secrets set "ConnectionStrings:SuBiletDb" "Host=localhost;Port=5432;Database=subilet;Username=postgres;Password=SIFRENIZ"
```

Varsayılan yönetici (`admin@subilet.com`) şifresi. En az 8 karakter; büyük harf, küçük harf ve rakam içermeli:

```bash
dotnet user-secrets set "VarsayilanYonetici:Sifre" "SuBilet.2026"
```

Mobil uygulamanın kullandığı JWT imza anahtarı. En az 32 karakter, rastgele olsun:

```bash
dotnet user-secrets set "Jwt:Anahtar" "$(openssl rand -base64 48)"
```

Verilmezse geliştirmede her açılışta geçici bir anahtar üretilir; bu durumda uygulama yeniden başlayınca mobildeki oturumlar düşer. Development dışında anahtar zorunludur.

### 5. Veritabanını oluşturun

```bash
dotnet ef database update
```

`subilet` veritabanı, tablolar, 81 il ve 5 örnek firma oluşturulur.

### 6. Çalıştırın

```bash
dotnet run        # ya da dosya kaydettikçe yenilenmesi için: dotnet watch
```

Tarayıcıda **http://localhost:5214** adresini açın. İlk açılışta roller (Admin, FirmaYetkilisi, Yolcu) ve yönetici hesabı kendiliğinden oluşur.

API'yi denemek için Swagger UI: **http://localhost:5214/swagger** (yalnızca Development ortamında açılır).

| Uç nokta | Açıklama |
|---|---|
| `GET/POST/PUT/DELETE /api/seferler` | Seferler. `GET /api/seferler?kalkisSehirId=6&varisSehirId=34&tarih=2026-12-10` yalnızca satıştaki seferleri döner; cevapta koltuk düzeni ve boş koltuk sayısı da var. Ekleme, güncelleme ve silme token ister: Admin her firmanın, Firma Yetkilisi yalnızca kendi firmasının seferlerini değiştirir (başka firma 403, satılmış bileti olan sefer 409) |
| `GET /api/seferler/{id}/koltuklar` | Koltuk düzeni, koltuk sayısı ve satılmış koltuklar (koltuk no + cinsiyet) |
| `GET /api/sehirler`, `GET /api/sehirler/{id}` | 81 il, Türkçe alfabe sırasıyla |
| `POST/PUT/DELETE /api/sehirler` | Şehir yönetimi (yalnızca Admin; aynı ad ya da plaka, seferde kullanılan şehir 409) |
| `GET /api/firmalar`, `GET /api/firmalar/{id}` | Firmalar; `?aktif=true` yalnızca aktif olanlar |
| `POST/PUT/DELETE /api/firmalar` | Firma yönetimi (yalnızca Admin; aynı ad, otobüsü ya da seferi olan firma 409) |
| `POST /api/hesap/kayit` | Yolcu kaydı; token döner (aynı e-posta: 409) |
| `POST /api/hesap/giris` | Giriş; token döner (hatalı: 401, 5 hatada kilit: 423) |
| `GET /api/hesap/ben` | Token'ın sahibi (token gerekir) |
| `GET /api/biletler` | Giriş yapan kullanıcının biletleri, sefer özetiyle (token gerekir) |
| `POST /api/biletler` | Bilet satın alma (simüle ödeme): sefer, kartın son 4 hanesi ve en fazla 5 yolcu; PNR kodlarını döner (token gerekir; koltuk doldu 409) |
| `GET /api/biletler/sorgula?pnr=&soyad=` | Üye olmadan PNR + soyadla bilet sorgulama; T.C. maskeli döner (bulunamazsa 404) |
| `POST /api/biletler/{id}/iptal` | Bilet iptali, kalkışa en az 1 saat kala (token gerekir; başkasının bileti 403, süre geçti 409) |

Token isteyen bir uç noktayı Swagger'da denemek için önce `/api/hesap/giris`'i çalıştırın, yanıttaki `token`'ı kopyalayın, sağ üstteki **Authorize** düğmesine yapıştırın. Mobil uygulama token'ı her istekte `Authorization: Bearer <token>` başlığıyla gönderir; web sitesi çerezle çalışmaya devam eder.

### 7. Giriş yapın

`admin@subilet.com` ve 4. adımda verdiğiniz şifreyle giriş yapın. Yönetici hesabı Admin rolündedir; sağ üstteki menüden **Yönetim Paneli**'ne (ya da doğrudan http://localhost:5214/Admin adresine) girebilirsiniz. Kendi kendine üye olan kullanıcılar Yolcu rolündedir; yönetim paneline giremez.

**Firma paneli:** Yönetim Paneli > Kullanıcılar sayfasında bir kullanıcıya firma seçip **Yetkili Yap** deyin. Kullanıcı yeniden giriş yapınca menüsünde **Firma Paneli** (http://localhost:5214/FirmaPaneli) görünür. Firma yetkilisi yalnızca kendi firmasının otobüs ve seferlerini yönetir, her seferin doluluğunu ve yolcu listesini görür. Satılmış bileti olan seferin otobüsü ve güzergâhı, yaklaşan seferinde bilet olan otobüsün koltuk düzeni değiştirilemez.

### Visual Studio ile (Windows)

1. `SuBilet.slnx` dosyasını açın.
2. Projeye sağ tık → **Manage User Secrets** → aşağıdakini yapıştırın:
   ```json
   {
     "ConnectionStrings": { "SuBiletDb": "Host=localhost;Port=5432;Database=subilet;Username=postgres;Password=SIFRENIZ" },
     "VarsayilanYonetici": { "Sifre": "SuBilet.2026" },
     "Jwt": { "Anahtar": "EN_AZ_32_KARAKTERLIK_RASTGELE_BIR_METIN_YAZIN" }
   }
   ```
3. Package Manager Console'da `Update-Database` çalıştırın.
4. Ctrl+F5 ile başlatın.

### Sık karşılaşılan hatalar

| Hata | Sebep / çözüm |
|---|---|
| `'SuBiletDb' bağlantı dizesi bulunamadı` | 4. adım yapılmamış. |
| `Connection refused` | PostgreSQL kapalı; 2. adım. |
| `password authentication failed` | Bağlantı dizesindeki kullanıcı adı ya da şifre yanlış. |
| `relation "AspNetRoles" does not exist` | 5. adım (`dotnet ef database update`) yapılmamış. |
| Yönetici girişi olmuyor | Yönetici şifresi ilk çalıştırmadan önce verilmemiş ya da kurallara uymuyor. Şifreyi verip uygulamayı yeniden başlatın. |

Bilet almak için bir sefer seçip koltuk ve yolcu bilgilerini girin; ödeme sayfası simülasyondur, kartınızdan para çekilmez. Deneme kartı: `4111 1111 1111 1111`, son kullanma tarihi olarak bu ay ya da sonrası, CVV olarak herhangi 3 hane. Veritabanına kartın yalnızca son 4 hanesi yazılır. Ödemeden sonra bilet onay sayfasında her yolcunun PNR kodu görünür; satın alınan biletler kullanıcı menüsündeki **Biletlerim** sayfasında aktif, geçmiş ve iptal edilen olarak listelenir. Bilet, kalkıştan en geç 1 saat öncesine kadar Biletlerim'den iptal edilebilir; koltuk yeniden satışa açılır, ödemedeki biletlerin hepsi iptal edilince ödeme İade durumuna geçer. Biletin QR kodlu PDF'i Biletlerim'den, onay sayfasından ya da üye olmadan **PNR Sorgula** sayfasından (PNR + yolcu soyadı) indirilir.

Veritabanını sıfırlamak için: `dotnet ef database drop` ardından `dotnet ef database update`.

## Proje yapısı

```
ŞuBilet/
├── SuBilet.slnx                 # çözüm dosyası
├── SuBilet.Tests/               # uçtan uca testler (xUnit + gerçek PostgreSQL)
└── SuBilet/                     # ASP.NET Core MVC projesi
    ├── Areas/Admin/             # yönetim paneli (/Admin, yalnızca Admin rolü)
    ├── Areas/FirmaPaneli/       # firma paneli (/FirmaPaneli, yalnızca firması atanmış Firma Yetkilisi)
    ├── Controllers/             # Home (ana sayfa, arama formu), Hesap (kayıt/giriş, profil), Seferler (arama sonuçları, koltuk seçimi, yolcu bilgileri), Odeme (simüle ödeme), Biletler (bilet onayı, Biletlerim, PNR sorgulama, PDF), Hata (özel hata sayfaları), SeferlerApi, SehirlerApi, FirmalarApi, HesapApi, BiletlerApi, PanelApi (/api/...)
    ├── DTOs/                    # API'nin istek ve yanıt sınıfları
    ├── Data/                    # AppDbContext, seed verisi, Identity ayarları
    ├── Dogrulama/               # T.C. kimlik no, telefon, kart numarası (Luhn) ve son kullanma tarihi doğrulama attribute'ları
    ├── Migrations/              # EF Core migration'ları
    ├── Models/                  # varlıklar ve ViewModel'ler
    ├── Servisler/               # sefer filtreleme ve sıralama, koltuk planı ve koltuk durumu, bilet satışı, iptali ve PDF'i, JWT üretimi
    ├── Views/
    ├── ViewComponents/          # ana sayfadaki popüler güzergâhlar
    └── wwwroot/                 # css, js, kütüphaneler
```

### Raporlar

Yönetim panelindeki **Raporlar** sayfası seçilen tarih aralığında (en fazla 92 gün) günlük satışı, ciroyu, en çok satılan güzergâhları ve firmalara göre doluluğu grafiklerle gösterir. Satış ve ciro biletin satış tarihine, doluluk seferin kalkış tarihine göredir. Bir sefer iptal edilince (yönetim paneli, firma paneli ya da API) satılmış biletlerinin hepsi iptal edilir ve ödemeleri iade edilir; raporda ciro yerine iade olarak görünür.

### Yönetim paneline yeni sayfa eklemek

1. Controller'ı `Areas/Admin/Controllers` altına koyun ve `AdminControllerBase`'den türetin. `[Area("Admin")]` ve `[Authorize(Roles = "Admin")]` bu sınıftan gelir; ayrıca yazmanız gerekmez.
2. View'ları `Areas/Admin/Views/<ControllerAdı>/` altına koyun; panel menüsü olan layout kendiliğinden kullanılır.
3. Menü bağlantısını `Areas/Admin/Views/Shared/_AdminLayout.cshtml` içindeki listeye bir satır olarak ekleyin.

### Testler

`SuBilet.Tests` projesi uygulamanın tamamını bellekte çalıştırır ve senaryoları HTTP istekleriyle, gerçek PostgreSQL veritabanında baştan sona dener. Her çalıştırma kendine ait geçici bir veritabanı açar (`subilet_test_...`), migration'ları uygular ve sonunda siler; geliştirme veritabanına dokunmaz. PostgreSQL açık olmalıdır.

```bash
# depo kökünde (SuBilet.slnx'in olduğu klasör)
dotnet test
```

Mac'te (Homebrew) ek ayar gerekmez: yerel sunucuya Mac kullanıcı adıyla bağlanılır. Windows'ta ya da şifreli kullanıcıda sunucu bilgisini ortam değişkeniyle verin (veritabanı adı yazılmaz):

```powershell
$env:SUBILET_TEST_DB = "Host=localhost;Port=5432;Username=postgres;Password=SIFRENIZ"
dotnet test
```

| Dosya | Ne dener |
|---|---|
| `MobilApiSenaryolari.cs` | Kayıt → arama → koltuk → satın alma → Biletlerim → PNR sorgulama → iptal ve ödemenin iadesi; aynı koltuğun iki kez ve aynı anda satılamaması; yan koltuk cinsiyet kuralı; kalkışa 1 saatten az kala iptal; token ve rol yetkileri (yolcu, firma yetkilisi, Admin); sefer iptal edilince biletlerin iadesi; panel özeti |
| `WebSenaryolari.cs` | Web sitesinde formlarla aynı akış (kayıt, yolcu bilgileri, Luhn'dan geçmeyen kart, ödeme, onay, PNR sorgulama, PDF, iptal); yönetim ve firma panelinin yetkisiz kullanıcıya kapalı olması; hatalı şifre; yönetim panelinden sefer iptali |
| `HataSayfalariTestleri.cs` | Özel 404 ve 500 sayfaları; API isteklerinin HTML yerine JSON/durum kodu alması |

### Hata sayfaları ve loglar

- **Hata sayfaları:** Bulunmayan adres ve kayıt 404, yetkisiz işlem 403, geçersiz form 400 için `Views/Hata/Durum.cshtml` gösterilir. Beklenmeyen bir hata olursa (Development dışındaki ortamlarda) kullanıcı ayrıntıyı değil yalnızca bir istek kodu görür; aynı kod log dosyasında hatanın yanında yazar. Development'ta hatanın ayrıntılı sayfası açılır. `/api` istekleri bu sayfalara yönlendirilmez: mobil uygulama durum kodunu ve `{ "message": ... }` gövdesini alır.
- **Loglar:** Serilog ile konsola ve `SuBilet/Logs/subilet-YYYYMMDD.log` dosyalarına yazılır (günlük dosya, son 14 gün saklanır, klasör depoya girmez). Her sayfa isteği tek satırdır (yöntem, adres, durum kodu, süre, kullanıcı). Bilet satışı ve iptali, sefer iptali, hatalı giriş denemeleri, hesap kilitlenmesi, yeni kayıtlar ve rol değişiklikleri ayrıca yazılır. Kart numarası, CVV ve T.C. kimlik no loglanmaz. Düzeyler `appsettings.json` > `Serilog` bölümünden değiştirilir.

## Çalışma düzeni (dal ve Pull Request)

Çakışmaları önlemek için kimse `main` dalına doğrudan göndermez. Her iş kendi dalında yapılır ve Pull Request (PR) ile birleştirilir:

```bash
git switch main && git pull                 # main'in son hâlini alın
git switch -c hafta3-otobus-crud            # işe uygun kısa bir dal adı
# ... kod yazın, küçük adımlarla commit atın ...
git push -u origin hafta3-otobus-crud
gh pr create --base main                     # ya da GitHub'da "Compare & pull request"
```

PR'ı başka bir üye gözden geçirip birleştirir. Birleştirmeden önce `main`'e giren yeni değişiklikleri dalınıza alın (`git pull origin main`); çakışma çıkarsa kendi dalınızda çözün.

## Haftalık ilerleme

| Hafta | İş | Durum |
|---|---|---|
| 1 | Depo, MVC projesi, README; PostgreSQL + EF Core, Şehir/Firma ve ilk migration; ortak layout ve sefer arama formu | Tamamlandı |
| 2 | Tüm varlıklar, Fluent API ilişkileri, 81 il + firma seed verisi; Identity, roller, varsayılan yönetici; kayıt/giriş, T.C. kimlik no ve telefon doğrulaması | Tamamlandı |
| 3 | Yönetim paneli; Şehir, Firma, Otobüs, Sefer CRUD; kullanıcı rol atama | Tamamlandı |
| 4 | Sefer arama ve sonuç listesi; firma/saat filtreleri ve sıralama; Web API (/api/seferler) + Swagger | Tamamlandı |
| 5 | Koltuk durumu servisi, koltuk haritası, yolcu bilgileri formu; mobil için JWT, /api/hesap ve /api/sehirler | Tamamlandı |
| 6 | Ödeme + bilet transaction'ı, simüle ödeme, PNR ve Biletlerim | Tamamlandı |
| 7 | Bilet iptali, PNR ile sorgulama, profil, firma paneli | Tamamlandı |
| 8 | Raporlar (Chart.js), PDF/QR bilet, API genişletme | Devam ediyor |
| 9 | Testler, hata sayfaları, mobil kontrol, README tamamlama | – |
