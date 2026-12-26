# AGENTS.md — RechLee Proje Anayasası ve Çoklu Ajan Orkestrasyon Rehberi

## 1. Proje Özeti
**RechLee**, TikTok ve Instagram benzeri; kullanıcıların kısa dikey videolar (**Reels**) ve fotoğraflar paylaşabildiği, içerikleri beğenebildiği, yorum yapabildiği ve diğer kullanıcıları takip edebildiği mobile-first sosyal medya platformudur.

## 2. Teknoloji Yığını ve Hedef Mimari
> **Önemli Not:** Bu belge yalnızca platform yönetişim ve mimari çerçevesini tanımlar. Onay alınana kadar uygulama kodu yazılmaz.

### Backend (`backend/` — C# / .NET 10 + PostgreSQL)
- **Mimari:** Clean Architecture (katı tek yönlü bağımlılık) ve **PostgreSQL** (`Npgsql`) veritabanı
  - `src/RechLee.Domain`: Entity'ler (`UserProfile`, `Post`, `PostLike`, `Comment`, `Follow`, `RefreshToken`), Enum'lar, Soft Delete sözleşmesi (`ISoftDeletable`), Domain istisnaları. **Sıfır** dış kütüphane veya altyapı bağımlılığı.
  - `src/RechLee.Application`: Use-Case / Servis veya CQRS işleyicileri, Request/Response `record` DTO'ları, `FluentValidation` doğrulayıcıları, haritalama, port arayüzleri (`IApplicationDbContext`, `IMediaStorageService`, `ITokenService`, `ICurrentUserService`).
  - `src/RechLee.Infrastructure`: PostgreSQL EF Core `DbContext`, `IEntityTypeConfiguration<T>` yapılandırmaları, Global Soft Delete filtresi, Migration'lar, ASP.NET Core Identity (`ApplicationUser : IdentityUser<Guid>`, `UserProfile` ile ortak `Guid` PK 1-1 eşleşme), JWT Bearer + SHA-256 Refresh Token rotasyonu, HTTP `206 Range` destekli güvenli yerel medya depolama.
  - `src/RechLee.API`: Thin `[ApiController]` RESTful uç noktaları (`/api/v1/...`), Global `IExceptionHandler` (`ProblemDetails`), Swagger/OpenAPI + JWT güvenlik şeması, Rate Limiting ve CORS yapılandırması.
  - `tests/RechLee.UnitTests` & `tests/RechLee.IntegrationTests`: `xUnit` birim testleri ve `WebApplicationFactory` entegrasyon testleri.

### Frontend (`frontend/` — Next.js + BFF Proxy + Bootstrap 5)
- **Mimari:** Next.js App Router + TypeScript (`strict: true`) + Bootstrap 5 (SCSS/CSS değişkenleri ile özelleştirilmiş, mobile-first responsive tasarım).
- **Oturum Güvenliği (BFF):** Backend JSON token döner; Next.js BFF Route Handler'ları Access/Refresh Token'ları `HttpOnly`, `Secure`, `SameSite=Lax` cookie'de saklayıp API'ye iletir.
- **Temel Ekranlar:** Dikey `scroll-snap` Reels akışı (Keşfet ve Takip Edilenler), Fotoğraf/Video Keşfet & Arama & Profil ızgarası, Takipçi/Takip listeleri, 1 seviye yanıtlı Yorum çekmecesi, İstemci ilk-kare thumbnail çıkarımlı medya yükleme ve avatar güncelleme.

---

## 3. Çoklu Ajan Kadrosu (`.agent/agents/`)

| Ajan | Dosya | Rol | Yazma Yetkisi | Sorumluluk Alanı |
| :--- | :--- | :--- | :--- | :--- |
| **Yönetici** | [yonetici.md](./.agent/agents/yonetici.md) | Orkestratör / PM | Tam (Koordinasyon + Dosya) | Görev parçalama, alt ajanlara delegasyon, API kontrat uyumu, kalite kapısı yönetimi |
| **Mimar** | [mimar.md](./.agent/agents/mimar.md) | Sistem Mimarı | Tam (Tasarım + İskelet) | Clean Architecture sınırları, ER veri modeli, DTO & REST kontratları, ADR kararları |
| **Geliştirici** | [gelistirici.md](./.agent/agents/gelistirici.md) | .NET 10 Backend Uzmanı | Tam (Backend + Test) | Domain, Application, Infrastructure, EF Core, Identity/JWT, API ve xUnit testleri |
| **Tasarımcı** | [tasarimci.md](./.agent/agents/tasarimci.md) | Frontend UI/UX Uzmanı | Tam (Frontend) | Next.js + Bootstrap 5 mobile-first arayüz, dikey Reels oynatıcı, responsive bileşenler |
| **Kod Düzenleyici** | [kod-duzenleyici.md](./.agent/agents/kod-duzenleyici.md) | **Salt Okunur Denetçi** | **Salt Okunur (`read_file`)** | Kod, mimari, güvenlik ve UI kurallarına uyum denetimi; `ONAY` / `RED` raporu üretimi |

---

## 4. Zorunlu İş Akışı ve Kalite Kapısı (Quality Gate)

1. **Planlama ve Sözleşme:** Yeni özellik veya modül öncesi `yonetici`, gereksinimleri netleştirir; mimari/şema/API kontratı gerekiyorsa `mimar` ajanını görevlendirir.
2. **Paralel veya Sıralı Geliştirme:** `gelistirici` (Backend + xUnit) ve `tasarimci` (Frontend) tanımlı kontratlara göre geliştirmeyi yapar; her ajan kendi alanında ilgili `SKILL.md` yönergelerini okur ve uygular.
3. **Salt Okunur Denetim (Zorunlu Kapı):** Her kod değişikliğinden sonra `yonetici`, mutlaka `kod-duzenleyici` ajanını çağırır.
   - `kod-duzenleyici` hiçbir dosyayı düzenlemez; yalnızca okur ve `.agent/rules/01`–`05` ile `.agent/skills/*` uyumluluğunu kontrol eder.
   - Çıktı `RED` ise `yonetici`, raporlanan dosya/satır bulgularını düzeltmesi için ilgili uzman ajana (`gelistirici` veya `tasarimci`) geri atar ve tekrar denetime sokar.
   - Yalnızca `ONAY` alındıktan ve ilgili build/test kontrolleri geçtikten sonra görev tamamlanır.

---

## 5. Beceriler (`.agent/skills/`) ve Kurallar (`.agent/rules/`)

### Beceriler (İhtiyaç Anında Yüklenir)
- `clean-architecture` — Katman bağımlılıkları, çözüm yapısı ve Domain/Application/Infrastructure ayrımı.
- `api-ve-dto` — RESTful uç noktalar, `record` DTO'lar, FluentValidation, cursor/sayfa sayfalama ve Swagger.
- `identity-guvenlik` — ASP.NET Core Identity, JWT + Refresh Token rotasyonu, IDOR ve dosya yükleme güvenliği.
- `responsive-reels-ui` — Next.js + Bootstrap 5 mobile-first dikey Reels kaydırma, `100dvh`, `IntersectionObserver` ve profil ızgarası.
- `solid-ve-test` — SOLID prensipleri, xUnit birim testleri ve `WebApplicationFactory` entegrasyon testleri.

### Zorunlu Proje Kuralları (Her Zaman Aktif)
- [01-kodlama-standartlari.md](./.agent/rules/01-kodlama-standartlari.md) — C# / .NET 10 ve TypeScript/Next.js kodlama, async ve temiz kod standartları.
- [02-dto-ve-guvenlik.md](./.agent/rules/02-dto-ve-guvenlik.md) — Entity sızdırma yasağı, FluentValidation, JWT/IDOR, yükleme ve CORS/RateLimit güvenliği.
- [03-veritabani-ve-migration.md](./.agent/rules/03-veritabani-ve-migration.md) — `IEntityTypeConfiguration`, `AsNoTracking`, indeksler, N+1 koruması ve EF migration disiplini.
- [04-hata-yonetimi.md](./.agent/rules/04-hata-yonetimi.md) — Merkezi `ProblemDetails` formatı, `IExceptionHandler`, boş `catch` yasağı ve istemci hata işleme.
- [05-ui-ve-responsive.md](./.agent/rules/05-ui-ve-responsive.md) — Mobile-first Bootstrap 5 düzeni, `100dvh` dikey Reels kuralları, loading/empty/error durumları ve XSS yasağı.
