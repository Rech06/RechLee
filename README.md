# RechLee — Dikey Reels Video ve Fotoğraf Paylaşım Platformu

> **Canlı Bağlantılar (Dağıtım Yer Tutucuları):**
> - **Canlı Demo (Web Uygulaması):** [Canlı Demo Bağlantısı Eklenecek](https://rechlee-web.example.com) *(Dağıtım sonrası canlı URL ile güncellenecektir)*
> - **Canlı API / Swagger UI:** [Canlı API & Swagger Bağlantısı Eklenecek](https://rechlee-api.example.com/swagger) *(Dağıtım sonrası canlı URL ile güncellenecektir)*

---

## 1. Proje Özeti ve Temel Özellikler

**RechLee**, TikTok ve Instagram deneyimini birleştiren; kullanıcıların kısa dikey videolar (**Reels**) ve fotoğraflar paylaşabildiği, içerikleri beğenebildiği, 1 seviye yanıtlı yorumlar yapabildiği ve diğer kullanıcıları takip edebildiği mobile-first, karanlık temalı bir sosyal medya platformudur.

### Öne Çıkan Özellikler
- **Dikey `scroll-snap` Reels & Fotoğraf Akışı (`/`):** `100dvh` yüksekliğinde pürüzsüz dikey kaydırma, masaüstünde ortalanmış `9:16` (`max-width: 430px`) sahne, `IntersectionObserver` (`threshold: 0.75`) ile yalnızca görünür tek videoyu oynatma ve **Keşfet** (`Explore`) / **Takip Edilenler** (`Following`) akış geçişi.
- **HTTP `206 Partial Content` Medya Akışı & Güvenli Yükleme:** Video ve görseller magic-byte imza doğrulaması (JPEG, PNG, WebP, MP4, WebM; `.svg`/XML engelli), boyut sınırları (`Photo <= 10 MB`, `ReelsVideo <= 50 MB`, `Thumbnail <= 2 MB`, `Avatar <= 5 MB`), `wwwroot` dışı `Guid` dosya saklama, `X-Content-Type-Options: nosniff` ve `Range` parça akışı ile sunulur.
- **İstemci Tarafı `<canvas>` İlk Kare Thumbnail Çıkarımı (`/create`):** Video seçildiğinde tarayıcıda gizli `<video>` + `<canvas>` üzerinden ilk kare otomatik çıkarılıp önizlenir, süre (`1..180 sn`) hesaplanır ve `multipart/form-data` ile gönderilir.
- **Etkileşimler, IDOR Koruması ve 1 Seviye Yorum Moderasyonu:**
  - Optimistic beğeni (`POST/DELETE /api/v1/posts/{id}/likes`) ve takip (`POST/DELETE /api/v1/users/{userId}/follow`) aksiyonları hata durumunda önceki duruma geri döner.
  - Yorumlarda yalnızca kök yorumlara yanıt (`ParentCommentId`, 1 seviye derinlik; 2. seviyede `422 Unprocessable Entity`), silmede ise **yorum sahibi veya gönderi sahibi** yetkilidir; üçüncü kişilere `403 Forbidden` dönülür.
- **Profil, Arama ve Takipçi/Takip Listeleri (`/profile/[username]`, `/search`):** 3 sütunlu medya ızgarası (`Tümü | Reels | Fotoğraflar`), avatar yükleme, kullanıcı adı ve profil bilgisi güncelleme (`AppUser` + `UserProfile` senkron), kullanıcı/gönderi arama ve cursor tabanlı (`CreatedAt`, `Id`) sayfalama.
- **Next.js BFF `HttpOnly` Cookie Oturumu & Rol Yetkilendirme:** Backend JSON JWT Access Token (`<= 15 dk`) + SHA-256 hash'li Refresh Token rotasyonu (+ iptal edilmiş token **reuse detection** ile tüm token ailesi iptali) sunar; Next.js BFF Route Handler'ları tokenları tarayıcı JS'inden gizleyerek `HttpOnly`, `SameSite=Lax` çerezlerde yönetir. `Admin` ve `User` rolleri ayrılmıştır.

---

## 2. Mimari Açıklama

Platform, bağımlılık yönü katı biçimde korunan **Clean Architecture (.NET 10)** arka ucu ile **Next.js BFF (Backend-for-Frontend)** ön yüzünden oluşur:

```text
Tarayıcı (Next.js Client Components, Bootstrap 5 Dark UI)
   │  (Ham JWT saklanmaz; yalnızca same-origin /api/* ve HttpOnly çerezler)
   ▼
Next.js BFF Route Handlers (src/RechLee.Web/src/app/api/*)
   │  • /api/auth/* (login, register, refresh, logout, me)
   │  • /api/proxy/[...path] (posts, comments, users, admin + 401 tekil refresh)
   │  • /api/v1/media/[bucket]/[fileName] (HTTP 206 Range + nosniff proxy)
   ▼
RechLee.API (.NET 10 Controllers, GlobalExceptionHandler, JWT Bearer, CORS, Rate Limiting, Swagger)
   ├── RechLee.Application (DTO'lar, FluentValidation, Servisler, Port Arayüzleri)
   │      └── RechLee.Domain (Saf C# Entity'ler, Enums, Invariant'lar — 0 dış bağımlılık)
   └── RechLee.Infrastructure (Npgsql EF Core AppDbContext, Identity, JwtTokenService, MagicByteMediaStorageService)
          └── PostgreSQL
```

- **Veri Modeli & İlişkiler (Mermaid ER Diyagramı):** [docs/er-diagram.md](./docs/er-diagram.md)
- **RESTful API Postman Koleksiyonu (v2.1.0):** [docs/api-collection.json](./docs/api-collection.json)

---

## 3. Kullanılan Teknolojiler ve Yapay Zeka Araçları

| Katman / Alan | Teknolojiler & Paketler |
| :--- | :--- |
| **Backend (.NET 10)** | C# / .NET 10, ASP.NET Core Web API (`Controllers`), `FluentValidation` (`12.2.0`), `Swashbuckle.AspNetCore` (`10.3.1`), `IExceptionHandler` (`ProblemDetails`) |
| **Veri & Kimlik** | PostgreSQL, `Npgsql.EntityFrameworkCore.PostgreSQL` (`10.0.4`), `Microsoft.AspNetCore.Identity.EntityFrameworkCore` (`10.0.16`), `Microsoft.AspNetCore.Authentication.JwtBearer` (`10.0.16`) |
| **Test & Kalite** | `xUnit` (`2.9.3`), `Microsoft.AspNetCore.Mvc.Testing` (`10.0.16` — `WebApplicationFactory<Program>`), `Microsoft.EntityFrameworkCore.InMemory` (`10.0.16`) |
| **Frontend & BFF** | Next.js (`15.5.x`, App Router), React (`19.1.x`), TypeScript (`strict: true`), Bootstrap (`5.3.x`), Bootstrap Icons (`1.13.x`) |
| **AI Çoklu Ajan Mimarisi** | Antigravity IDE üzerinde tanımlı yönetişim anayasası ([AGENTS.md](./AGENTS.md)), uzman ajanlar ([.agent/agents/](./.agent/agents/)), alan becerileri ([.agent/skills/](./.agent/skills/)), zorunlu kurallar ([.agent/rules/](./.agent/rules/)) ve prompt günlüğü ([PROMPTS.md](./PROMPTS.md)) |

---

## 4. Yerel Kurulum ve Çalıştırma Adımları

### Gereksinimler
- [.NET 10 SDK](https://dotnet.microsoft.com/) (`10.0.x`)
- [PostgreSQL](https://www.postgresql.org/) (`16+` önerilir)
- [Node.js](https://nodejs.org/) (`22+` LTS veya üzeri) ve `npm`

### A. Backend Yapılandırması ve Çalıştırma (`RechLee.API`)

1. Kök dizindeki [appsettings.example.json](./appsettings.example.json) şablonunu referans alarak gizli bilgileri **asla kaynak koda yazmadan** `dotnet user-secrets` üzerinden tanımlayın:
   ```powershell
   dotnet user-secrets init --project src/RechLee.API
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=rechlee;Username=postgres;Password=<YOUR_DB_PASSWORD>" --project src/RechLee.API
   dotnet user-secrets set "Jwt:Key" "<EN_AZ_32_BYTE_GUCLU_RASTGELE_ANAHTAR>" --project src/RechLee.API
   dotnet user-secrets set "SeedData:AdminPassword" "<YOUR_ADMIN_PASSWORD>" --project src/RechLee.API
   dotnet user-secrets set "SeedData:UserPassword" "<YOUR_USER_PASSWORD>" --project src/RechLee.API
   ```
2. PostgreSQL veritabanı şemasını EF Core CLI üzerinden kontrollü biçimde oluşturup güncelleyin (`Program.cs` başlangıçta otomatik `Database.Migrate()` veya `SeedData.SeedAsync()` çalıştırmaz; başlangıç migration'ı depoda ön-üretilmiş değildir):
   ```powershell
   dotnet ef migrations add InitialCreate --project src/RechLee.Infrastructure --startup-project src/RechLee.API --output-dir Persistence/Migrations
   dotnet ef database update --project src/RechLee.Infrastructure --startup-project src/RechLee.API
   ```
   *(Not: `dotnet-ef` aracı kurulu değilse `dotnet tool install --global dotnet-ef` ile yükleyebilirsiniz. Örnek başlangıç verileri için `SeedData.SeedAsync()` programatik olarak veya `SeedDataTests` aracılığıyla çağrılabilir; aksi halde `/api/v1/auth/register` üzerinden yeni kullanıcı oluşturabilirsiniz.)*
3. Çözümü derleyip API'yi başlatın (varsayılan yerel URL: `http://localhost:5103`):
   ```powershell
   dotnet build RechLee.slnx
   dotnet run --project src/RechLee.API
   ```
4. Geliştirme ortamında Swagger/OpenAPI dokümantasyonuna erişin:
   - `http://localhost:5103/swagger`

### B. Frontend (Next.js BFF) Kurulumu ve Çalıştırma (`src/RechLee.Web`)

1. Ortam değişkeni şablonunu kopyalayın:
   ```powershell
   Copy-Item src/RechLee.Web/.env.example src/RechLee.Web/.env.local
   ```
   *(Varsayılan içerik: `RECHLEE_API_BASE_URL=http://localhost:5103`)*
2. Bağımlılıkları yükleyip geliştirme sunucusunu başlatın (`http://localhost:3000`):
   ```powershell
   cd src/RechLee.Web
   npm install
   npm run dev
   ```
   *(Windows PowerShell ExecutionPolicy kısıtlıysa `npm` yerine `npm.cmd` kullanabilirsiniz.)*

### C. Doğrulama Komutları (Build & Test)

```powershell
# Backend derleme ve tüm xUnit birim + WebApplicationFactory entegrasyon testleri
dotnet build RechLee.slnx --no-incremental
dotnet test RechLee.slnx --no-build

# Frontend TypeScript tip kontrolü ve production derlemesi
cd src/RechLee.Web
npm run typecheck
npm run build
```

---

## 5. Masaüstü ve Mobil Ekran Görüntüleri

Ekran görüntüleri [assets/](./assets/README.md) klasörüne eklendikten sonra aşağıdaki önizleme tablosu üzerinden sergilenecektir:

| Görünüm | Hedef Çözünürlük | Planlanan Dosya Yolu | Durum |
| :--- | :--- | :--- | :--- |
| Masaüstü Reels Akışı (`9:16` Sahne + Sol Menü) | `1440x900` | `assets/desktop-reels-feed.png` | *Ekran görüntüsü eklenecek* |
| Masaüstü Profil Izgarası & Takip Modalı | `1440x900` | `assets/desktop-profile-grid.png` | *Ekran görüntüsü eklenecek* |
| Masaüstü İçerik Yükleme & Canvas Thumbnail | `1440x900` | `assets/desktop-create-thumbnail.png` | *Ekran görüntüsü eklenecek* |
| Mobil Dikey `100dvh` Reels Akışı | `375x812` | `assets/mobile-reels-feed.png` | *Ekran görüntüsü eklenecek* |
| Mobil Alt Yorum Çekmecesi (1 Seviye Yanıt) | `375x812` | `assets/mobile-comments-drawer.png` | *Ekran görüntüsü eklenecek* |

---

## 6. Demo Video

- **60–90 Saniyelik Platform Tanıtım Videosu:** *Demo video bağlantısı (YouTube / Loom / MP4) kayıt sonrası buraya eklenecektir.*

---

## 7. Yapay Zeka Kullanım Beyanı

Bu proje, **Antigravity IDE** içerisinde yapılandırılmış çoklu ajan orkestrasyonu (`yonetici`, `mimar`, `gelistirici`, `tasarimci` ve salt okunur denetçi `kod-duzenleyici`) ile proje anayasası (`AGENTS.md`), alan becerileri (`.agent/skills/`) ve kodlama/güvenlik kuralları (`.agent/rules/`) çerçevesinde geliştirilmiştir. Yapay zeka ajanları Clean Architecture katmanlarının, EF Core/PostgreSQL yapılandırmalarının, Next.js BFF arayüzünün ve xUnit testlerinin üretiminde yardımcı olarak kullanılmış; tüm mimari sınırlar, güvenlik politikaları ve derleme/test çıktıları bağımsız denetim ve yerel doğrulama araçlarıyla kontrol edilmiştir. Süreç boyunca kullanılan temel komutlar ve doğrulama adımları [PROMPTS.md](./PROMPTS.md) dosyasında kayıt altına alınmıştır.

---

## Lisans

Bu proje [MIT Lisansı](./LICENSE) altında lisanslanmıştır.
