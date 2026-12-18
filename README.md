# Veteriner Kliniği Randevu ve Hasta Takip Sistemi

Sakarya Üniversitesi, Web Programlama dersi, 2026-2027 Güz dönemi proje ödevi.

| Bilgi | Değer |
|---|---|
| Öğrenci No | B241210382 |
| Ad Soyad | Erdem Talha Akkaya |
| Ders Grubu | 1-A |
| GitHub Reposu | https://github.com/erdemakkayaa/VeterinerKlinik |

> Bu README aynı zamanda projenin raporudur.

## İçindekiler

1. [Proje Hakkında](#1-proje-hakkında)
2. [Kullanılan Teknolojiler](#2-kullanılan-teknolojiler)
3. [Mimari ve Klasör Yapısı](#3-mimari-ve-klasör-yapısı)
4. [Roller ve Yetkiler](#4-roller-ve-yetkiler)
5. [Veritabanı Tasarımı (ER Diyagramı)](#5-veritabanı-tasarımı-er-diyagramı)
6. [Randevu Sistemi ve Çakışma Kontrolü](#6-randevu-sistemi-ve-çakışma-kontrolü)
7. [Ekran Görüntüleri](#7-ekran-görüntüleri)
8. [REST API](#8-rest-api)
9. [MCP Sunucusu](#9-mcp-sunucusu)
10. [Güvenlik](#10-güvenlik)
11. [Kurulum ve Çalıştırma](#11-kurulum-ve-çalıştırma)

## 1. Proje Hakkında

ASP.NET Core MVC (.NET 10) ile geliştirilen bu uygulamada:

- **Admin:** klinik hizmetlerini (süre ve ücretleriyle), veteriner hekimleri, hekimlerin uzmanlık alanlarını, verebildikleri hizmetleri ve çalışma saatlerini tanımlar.
- **Üye (hayvan sahibi):** üye olur, birden fazla evcil hayvan ve aşı kaydı ekler. Hayvanı, hizmeti ve hekimi seçip randevu alır.
- **Veteriner:** kendi randevularını onaylar veya reddeder, tamamlanan randevuya muayene notu girer.

Uygulama üç parçadan oluşur. Üçü de aynı servis katmanını kullanır:

1. **MVC web uygulaması:** tam CRUD, rol tabanlı yetkilendirme, randevu sistemi, Admin paneli
2. **REST API:** DTO döndüren, LINQ ile filtreleme yapan uç noktalar (`/api/...`)
3. **MCP sunucusu:** yapay zekâ asistanlarının çağırabileceği araçlar (`/mcp`)

## 2. Kullanılan Teknolojiler

| Teknoloji | Kullanım |
|---|---|
| ASP.NET Core MVC (.NET 10) | Web uygulaması ve REST API |
| Entity Framework Core 10 (Code First, Migration) | Veritabanı erişimi: SQL Server LocalDB (Windows), SQLite (macOS/Linux) |
| LINQ | Filtreleme, gruplama (ciro raporu), uygun saat hesabı |
| ASP.NET Core Identity | Üyelik, giriş, roller, cookie ve Bearer anahtar doğrulaması |
| ModelContextProtocol.AspNetCore 2.4.1 | MCP sunucusu (Streamable HTTP) |
| Bootstrap 5, jQuery Validation | Arayüz ve istemci tarafı doğrulama |

## 3. Mimari ve Klasör Yapısı

```
src/VeterinerKlinik/
├── Models/          Entity sınıfları (Hizmet, Veteriner, MusaitlikSaati, EvcilHayvan, AsiKaydi, Randevu, Kullanici)
├── Data/            UygulamaDbContext, Migrations, VeriTohumlayici (rol, admin ve örnek veri)
├── Services/        İş kuralları: ErisimServisi, RandevuServisi, RaporServisi, AsiTakvimi
├── Controllers/     MVC controller'ları
│   └── Api/         REST API controller'ları
├── Mcp/             MCP araçları (KlinikAraclari)
├── Dtos/            API'nin döndürdüğü DTO'lar
├── ViewModels/      Form modelleri
└── Views/           Razor görünümleri
```

**Ortak servis katmanı:** randevu oluşturma, çakışma kontrolü, uygun saat hesabı ve "kim hangi kaydı görebilir" kuralı `Services/` klasöründe tek bir yerde yazıldı. MVC formu, `POST /api/randevular` ve MCP'deki `randevu_olustur` aracı aynı `RandevuServisi.OlusturAsync` metodunu çağırır. Bu sayede bir kural değiştiğinde üç arayüz de aynı anda güncellenmiş olur.

```mermaid
flowchart LR
    MVC[MVC Controller'lar] --> S
    API[REST API /api] --> S
    MCP[MCP Sunucusu /mcp] --> S
    subgraph S[Servis Katmanı]
        R[RandevuServisi]
        E[ErisimServisi]
        RP[RaporServisi]
    end
    S --> DB[(SQL Server<br/>EF Core)]
```

## 4. Roller ve Yetkiler

| İşlem | Admin | Veteriner | Üye |
|---|:-:|:-:|:-:|
| Hizmet ve veteriner listesini görme | ✔ | ✔ | ✔ (giriş yapmadan da) |
| Hizmet ekleme, düzenleme, silme | ✔ | | |
| Veteriner, hizmet ataması ve çalışma saatleri | ✔ | | |
| Evcil hayvan ve aşı kaydı | Tümü | Tümünü görür, aşı ekler | Yalnızca kendi hayvanları |
| Randevu alma | ✔ | | ✔ (kendi hayvanı için) |
| Randevu onaylama / reddetme | Tümü | Yalnızca kendi randevuları | |
| Muayene notu girme (tamamlama) | ✔ | Yalnızca kendi randevuları | |
| Randevu iptali | ✔ | ✔ | Kendi randevuları |
| Admin paneli ve ciro raporu | ✔ | | |

- Admin hesabı ilk çalıştırmada otomatik oluşturulur: **b241210382@sakarya.edu.tr / sau**
- Şifre "sau" Identity'nin varsayılan kurallarına uymadığı için şifre kuralları `Program.cs` içinde gevşetildi.
- Üye olan herkes otomatik olarak `Uye` rolünü alır. Veteriner hesabını Admin, veteriner eklerken açar.

**Örnek veriler:** veritabanı boşsa 5 hizmet, 3 veteriner, 1 üye, 2 hayvan, aşı kayıtları ve randevular otomatik eklenir.
- Veteriner girişi: veteriner1@klinik.com / vet123
- Üye girişi: uye@ornek.com / uye123

## 5. Veritabanı Tasarımı (ER Diyagramı)

```mermaid
erDiagram
    KULLANICI ||--o{ EVCIL_HAYVAN : "sahibidir"
    KULLANICI |o--o| VETERINER : "giriş hesabı"
    VETERINER ||--o{ MUSAITLIK_SAATI : "çalışır"
    VETERINER }o--o{ HIZMET : "verir (VeterinerHizmet)"
    EVCIL_HAYVAN ||--o{ ASI_KAYDI : "yapılır"
    EVCIL_HAYVAN ||--o{ RANDEVU : "alır"
    HIZMET ||--o{ RANDEVU : "için"
    VETERINER ||--o{ RANDEVU : "yürütür"

    KULLANICI {
        string Id PK
        string Email
        string Ad
        string Soyad
    }
    HIZMET {
        int Id PK
        string Ad
        string Aciklama
        int SureDakika
        decimal Ucret
    }
    VETERINER {
        int Id PK
        string Ad
        string Soyad
        string UzmanlikAlani
        string Telefon
        string KullaniciId FK
    }
    MUSAITLIK_SAATI {
        int Id PK
        int VeterinerId FK
        int Gun
        time BaslangicSaati
        time BitisSaati
    }
    EVCIL_HAYVAN {
        int Id PK
        string Ad
        string Tur
        string Irk
        date DogumTarihi
        decimal Kilo
        string FotografYolu
        string SahipId FK
    }
    ASI_KAYDI {
        int Id PK
        int EvcilHayvanId FK
        string AsiAdi
        date YapildigiTarih
        date SonrakiDozTarihi
    }
    RANDEVU {
        int Id PK
        int EvcilHayvanId FK
        int HizmetId FK
        int VeterinerId FK
        datetime BaslangicZamani
        int SureDakika
        decimal Ucret
        string Durum
        string MuayeneNotu
        datetime OlusturmaZamani
    }
```

**Tasarım kararları:**

- **Veteriner ve Hizmet arasında çoka çok ilişki var.** `VeterinerHizmet` ara tablosuyla kuruluyor.
- **Silme davranışları:**
  - Veteriner silinince müsaitlik saatleri de silinir (Cascade).
  - Hayvan silinince aşı kayıtları da silinir (Cascade).
  - Randevusu olan hayvan, hizmet veya veteriner silinemez (Restrict). Böylece geçmiş kayıtlar korunur.
- **Randevu kaydı bilgileri kopyalar.** Süre ve ücret randevu anında hizmetten kopyalanır. Hizmetin fiyatı sonradan değişse de eski randevunun bilgisi bozulmaz.
- **Çakışma sorgusu için indeks var.** `(VeterinerId, BaslangicZamani)` alanlarında indeks bulunur.
- **Durum metin olarak saklanır.** `Durum` alanı veritabanında `Bekliyor`, `Onaylandi` gibi metinlerle tutulur.

## 6. Randevu Sistemi ve Çakışma Kontrolü

Randevu her zaman **Bekliyor** durumunda oluşur. Admin veya ilgili veteriner onaylar ya da reddeder.

```mermaid
stateDiagram-v2
    [*] --> Bekliyor: Üye randevu alır
    Bekliyor --> Onaylandi: Admin / Veteriner
    Bekliyor --> Reddedildi: Admin / Veteriner
    Onaylandi --> Tamamlandi: Muayene notu girilir
    Bekliyor --> IptalEdildi: Üye / Personel
    Onaylandi --> IptalEdildi: Üye / Personel
```

`RandevuServisi.OlusturAsync` randevuyu kaydetmeden önce şunları kontrol eder:

1. Hayvan, kullanıcının kendi hayvanı mı? (Admin için hepsi)
2. Seçilen veteriner bu hizmeti veriyor mu?
3. Saat geçmişte mi?
4. **Müsaitlik:** randevu, hekimin o günkü çalışma aralığına **hizmet süresiyle birlikte** sığıyor mu?
5. **Hekim çakışması:** hekimin aktif (Bekliyor, Onaylandı veya Tamamlandı) bir randevusuyla zaman aralığı kesişiyor mu? İki aralığın kesişme şartı `mevcut.Baslangic < yeniBitis && yeniBaslangic < mevcut.Bitis` şeklindedir ve bitiş zamanları hizmet süresiyle hesaplanır.
6. Aynı hayvanın aynı saatte başka bir randevusu var mı?

Kurallardan biri tutmazsa kullanıcıya nedenini söyleyen bir mesaj gösterilir. Örneğin: *"Ayşe Yılmaz 09:00-09:30 arasında başka bir randevuda. Lütfen başka bir saat seçin."*

Randevu formunda hizmet ve tarih seçilince, `UygunSaatlerAsync` ile hesaplanan boş saatler 15 dakikalık adımlarla listelenir. Bir saate tıklamak formu doldurur.

## 7. Ekran Görüntüleri

> Görüntüler uygulama macOS üzerinde (SQLite ile) örnek verilerle çalıştırılarak alınmıştır.

| Ana sayfa | Admin paneli |
|---|---|
| ![Ana sayfa](docs/ekran-goruntuleri/01-ana-sayfa.png) | ![Admin paneli](docs/ekran-goruntuleri/02-admin-paneli.png) |

| Veterinerler | Evcil hayvan detayı ve aşılar |
|---|---|
| ![Veterinerler](docs/ekran-goruntuleri/03-veterinerler.png) | ![Hayvan detay](docs/ekran-goruntuleri/04-hayvan-detay.png) |

| Randevu alma (uygun saatler) | Çakışma uyarısı |
|---|---|
| ![Randevu al](docs/ekran-goruntuleri/05-randevu-al.png) | ![Çakışma](docs/ekran-goruntuleri/06-cakisma-uyarisi.png) |

| REST API çıktısı (`/api/veterinerler`) | MCP Inspector: `asi_takvimi` |
|---|---|
| ![API](docs/ekran-goruntuleri/07-api-veterinerler.png) | ![MCP](docs/ekran-goruntuleri/08-mcp-inspector.png) |

## 8. REST API

Tüm uç noktalar entity yerine **DTO** döndürür. Böylece döngüsel ilişkiler ve hassas alanlar (kullanıcı id'leri gibi) dışarı çıkmaz. Örnek istekler `src/VeterinerKlinik/VeterinerKlinik.http` dosyasındadır.

| Metot | Adres | Açıklama | Yetki |
|---|---|---|---|
| GET | `/api/veterinerler?uzmanlik=` | Tüm veteriner hekimler (uzmanlık filtresi) | Herkes |
| GET | `/api/veterinerler/{id}` | Tek hekim | Herkes |
| GET | `/api/veterinerler/uygun?tarih=&hizmetId=` | Belirli tarihte, seçilen hizmet için uygun hekimler ve boş saatleri | Herkes |
| GET | `/api/hizmetler?maksUcret=` | Hizmetler | Herkes |
| GET | `/api/hayvanlar/{id}/asilar` | Aşı geçmişi ve yaklaşan aşılar | Sahibi, Veteriner, Admin |
| GET | `/api/raporlar/hizmetler?baslangic=&bitis=` | Hizmet türüne göre randevu sayısı ve ciro | Admin |
| GET | `/api/randevular?durum=` | Kullanıcının görebildiği randevular | Giriş yapmış |
| POST | `/api/randevular` | Randevu oluşturma (Bekliyor) | Üye, Admin |
| POST | `/api/token` | MCP istemcisi için Bearer erişim anahtarı | Herkes |

**Durum kodları:**
- `200`: başarılı sorgu
- `201 Created`: randevu oluştu, `Location` başlığı da döner
- `400`: eksik parametre veya çakışma, Türkçe açıklamayla
- `401`: giriş yapılmamış
- `403`: rol yetersiz
- `404`: kayıt bulunamadı. Başka bir üyenin hayvanı için de 404 döner, böylece kaydın var olduğu bile belli olmaz.

### Örnek istek ve cevaplar

**Belirli bir tarihte uygun hekimler.** Burada kısırlaştırma hizmetini yalnızca cerrah verdiği için tek hekim döner:

```http
GET /api/veterinerler/uygun?tarih=2026-12-21&hizmetId=3
```
```json
200 OK
[
  {
    "veterinerId": 2,
    "adSoyad": "Mehmet Demir",
    "uzmanlikAlani": "Cerrahi",
    "bosSaatler": ["09:00", "09:15", "09:30", "...", "15:00"]
  }
]
```

**Eksik parametre:**

```http
GET /api/veterinerler/uygun?hizmetId=1
```
```json
400 Bad Request
{ "mesaj": "tarih (yyyy-MM-dd) ve hizmetId parametreleri zorunludur." }
```

**Aşı geçmişi ve yaklaşan aşılar.** `kalanGun` negatifse doz gecikmiştir:

```http
GET /api/hayvanlar/1/asilar
```
```json
200 OK
{
  "hayvanId": 1,
  "hayvanAdi": "Pamuk",
  "tur": "Kedi",
  "gecmis": [
    { "id": 5, "asiAdi": "İç Parazit", "yapildigiTarih": "2026-08-16", "sonrakiDozTarihi": "2026-12-11", "kalanGun": -5 },
    { "id": 4, "asiAdi": "Kuduz", "yapildigiTarih": "2026-06-16", "sonrakiDozTarihi": "2027-06-16", "kalanGun": 182 },
    { "id": 3, "asiAdi": "Kedi Karma (FVRCP)", "yapildigiTarih": "2026-01-16", "sonrakiDozTarihi": "2027-01-05", "kalanGun": 20 }
  ],
  "yaklasan": [
    { "id": 5, "asiAdi": "İç Parazit", "yapildigiTarih": "2026-08-16", "sonrakiDozTarihi": "2026-12-11", "kalanGun": -5 },
    { "id": 3, "asiAdi": "Kedi Karma (FVRCP)", "yapildigiTarih": "2026-01-16", "sonrakiDozTarihi": "2027-01-05", "kalanGun": 20 },
    { "id": 4, "asiAdi": "Kuduz", "yapildigiTarih": "2026-06-16", "sonrakiDozTarihi": "2027-06-16", "kalanGun": 182 }
  ]
}
```

**Hizmet türüne göre randevu sayısı ve ciro.** Yalnızca Admin görebilir. Sorgu, LINQ `GroupBy` ile veritabanında gruplanır:

```http
GET /api/raporlar/hizmetler
```
```json
200 OK
{
  "baslangic": null,
  "bitis": null,
  "toplamRandevu": 5,
  "toplamCiro": 1050.0,
  "hizmetler": [
    { "hizmetId": 1, "hizmetAdi": "Genel Muayene", "randevuSayisi": 3, "tamamlananSayisi": 1, "ciro": 600.0 },
    { "hizmetId": 2, "hizmetAdi": "Aşı Uygulaması", "randevuSayisi": 1, "tamamlananSayisi": 1, "ciro": 450.0 },
    { "hizmetId": 4, "hizmetAdi": "Diş Temizliği", "randevuSayisi": 1, "tamamlananSayisi": 0, "ciro": 0.0 }
  ]
}
```

Aynı istek Üye ile yapılırsa `403 Forbidden`, giriş yapılmadan yapılırsa `401 Unauthorized` döner.

**Randevu oluşturma ve çakışma:**

```http
POST /api/randevular
Content-Type: application/json

{ "evcilHayvanId": 1, "hizmetId": 1, "veterinerId": 1, "baslangic": "2026-12-17T09:00:00" }
```
```json
201 Created
{ "id": 6, "hayvanAdi": "Pamuk", "hizmetAdi": "Genel Muayene", "veteriner": "Ayşe Yılmaz",
  "baslangic": "2026-12-17T09:00:00", "bitis": "2026-12-17T09:30:00", "ucret": 600, "durum": "Bekliyor" }
```

Aynı istek tekrar gönderilirse:

```json
400 Bad Request
{ "mesaj": "Ayşe Yılmaz 09:00-09:30 arasında başka bir randevuda. Lütfen başka bir saat seçin." }
```

## 9. MCP Sunucusu

Uygulama, resmî `ModelContextProtocol.AspNetCore` paketiyle `/mcp` adresinde bir MCP sunucusu (Streamable HTTP) sunar. Araçlar `Mcp/KlinikAraclari.cs` içindedir ve **MVC ile REST API'nin kullandığı servisleri** çağırır.

| Araç | Tür | Açıklama |
|---|---|---|
| `hizmetler()` | Okuma | Hizmetleri id, süre ve ücretle listeler |
| `uygun_saatler(hizmetId, tarih)` | Okuma | O gün boş olan hekim ve saatleri listeler |
| `asi_takvimi(hayvanAdi)` | Okuma | Evcil hayvanın geçmiş ve yaklaşan aşılarını döner |
| `randevu_olustur(hayvanAdi, hizmetId, veterinerId, tarihSaat)` | **Yazma** | "Bekliyor" durumunda randevu oluşturur. Çakışma varsa nedenini açıklar |

**Yetkilendirme:**
- `/mcp` uç noktası giriş yapmış kullanıcı ister. Giriş yapmadan bağlanınca 401 döner.
- MCP istemcisi önce `POST /api/token` adresine e-posta ve şifre gönderip bir **Bearer** erişim anahtarı alır, sonra `Authorization: Bearer <anahtar>` başlığıyla bağlanır.
- Araçlar kullanıcının rolüne göre çalışır. Üye yalnızca kendi hayvanlarının aşılarını görebilir ve yalnızca kendi hayvanı için randevu oluşturabilir. Başka birinin hayvan adını yazarsa "bulunamadı" cevabı alır.

**Örnek araç çağrıları** (uye@ornek.com ile):

```
> asi_takvimi(hayvanAdi: "Pamuk")
Pamuk (Kedi)
Yaklaşan aşılar:
  - İç Parazit: 12.12.2026 (5 gün GECİKTİ)
  - Kedi Karma (FVRCP): 06.01.2027 (20 gün sonra)
  - Kuduz: 17.06.2027 (182 gün sonra)
Geçmiş aşılar:
  - 17.08.2026: İç Parazit
  - 17.06.2026: Kuduz
  - 17.01.2026: Kedi Karma (FVRCP)

> randevu_olustur(hayvanAdi: "Pamuk", hizmetId: 2, veterinerId: 1, tarihSaat: "2026-12-18 09:00")
Pamuk için 18.12.2026 09:00 randevusu oluşturuldu. Onay bekleniyor. Randevu no: 6.

> randevu_olustur(... aynı saat ...)
Randevu oluşturulamadı: Ayşe Yılmaz 09:00-09:15 arasında başka bir randevuda. Lütfen başka bir saat seçin.

> randevu_olustur(... tarihSaat: "2026-12-18 20:00")
Randevu oluşturulamadı: Ayşe Yılmaz o gün yalnızca 09:00-17:00 saatlerinde çalışıyor. "Aşı Uygulaması" 15 dakika sürüyor ve bu aralığa sığmalı.
```

**MCP Inspector ile test:**

1. Uygulamayı `http` profiliyle çalıştırın (`http://localhost:5011`).
2. `src/VeterinerKlinik/VeterinerKlinik.http` dosyasındaki `POST /api/token` isteğini çalıştırıp `accessToken` değerini kopyalayın.
3. Bir terminalde `npx @modelcontextprotocol/inspector` çalıştırın.
4. Inspector'da Transport olarak **Streamable HTTP**, URL olarak `http://localhost:5011/mcp` seçin. Authentication bölümüne Bearer anahtarını girip **Connect**'e basın.
5. **Tools** sekmesinden araçları çalıştırın.

![MCP Inspector](docs/ekran-goruntuleri/08-mcp-inspector.png)

## 10. Güvenlik

- **Id ile erişim engeli:** bir üye adres çubuğunda id değiştirerek başka bir üyenin hayvanına, aşı kaydına veya randevusuna ulaşamaz.
  - Tüm sorgular `ErisimServisi.GorulebilirHayvanlar` ve `RandevuServisi.GorulebilirRandevular` ile kullanıcıya göre filtrelenir.
  - Yetkisiz kayıt için **404** döner.
- **Rol kontrolü:** controller ve action'larda `[Authorize(Roles = ...)]` kullanılır. Rol adları `Roller` sınıfında sabittir.
- **CSRF koruması:** tüm POST formlarında `[ValidateAntiForgeryToken]` vardır.
- **Over-posting koruması:** formlar `[Bind]` veya ayrı ViewModel kullanır. Örneğin üye, formdan başka bir `SahipId` gönderse bile yok sayılır.
- **Açık yönlendirme koruması:** girişten sonra yalnızca site içi adreslere dönülür (`Url.IsLocalUrl`).
- **Dosya yükleme:**
  - Yalnızca jpg, png ve webp kabul edilir, en fazla 2 MB.
  - Dosya adı rastgele (GUID) verilir.
  - Yüklenen dosyalar `.gitignore` ile repoya girmez.
- **Doğrulama:**
  - Sunucu tarafında DataAnnotations ve ek kurallar var. Örneğin doğum tarihi gelecekte olamaz, sonraki doz yapıldığı tarihten sonra olmalıdır.
  - İstemci tarafında jQuery Validation kullanılır.
- **Gizli bilgi yok:** bağlantı cümlesi Windows kimlik doğrulaması (LocalDB) kullanır, repoda şifre veya API anahtarı yoktur.

## 11. Kurulum ve Çalıştırma

**Gereksinimler:** .NET 10 SDK. MCP testi için Node.js gerekir.

- **Windows:** SQL Server LocalDB kullanılır (Visual Studio 2022 ile gelir).
- **macOS / Linux:** LocalDB olmadığı için otomatik olarak SQLite kullanılır. Veritabanı `veterinerklinik.db` dosyasında oluşur, ek kurulum gerekmez.
- Seçimi zorlamak için `appsettings.json` dosyasına `"VeritabaniSaglayici": "Sqlite"` veya `"SqlServer"` eklenebilir.

```bash
git clone https://github.com/erdemakkayaa/VeterinerKlinik.git
cd VeterinerKlinik/src/VeterinerKlinik
dotnet run --launch-profile http
```

- Uygulama açılırken migration'ları uygular, rolleri, admin hesabını ve örnek verileri oluşturur. Ayrıca `Update-Database` komutu gerekmez.
- Tarayıcıda `http://localhost:5011` adresini açın.
- Farklı bir SQL Server kullanmak için `appsettings.json` içindeki `ConnectionStrings:VarsayilanBaglanti` değerini değiştirin.

| Hesap | E-posta | Şifre |
|---|---|---|
| Admin | b241210382@sakarya.edu.tr | sau |
| Veteriner | veteriner1@klinik.com | vet123 |
| Üye | uye@ornek.com | uye123 |
