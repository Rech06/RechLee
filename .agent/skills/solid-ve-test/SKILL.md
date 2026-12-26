---
name: solid-ve-test
description: >-
  RechLee kod tabanında SOLID tasarım prensiplerini uygulamak, bağımlılıkları soyutlamak,
  xUnit birim testleri ve WebApplicationFactory entegrasyon testleri yazıp çalıştırmak
  için bu beceriyi kullanın.
---

# SOLID Prensipleri ve xUnit Test Stratejisi (RechLee)

Bu beceri, **RechLee** kodunun bakım yapılabilir, genişletilebilir ve otomatik testlerle güvence altına alınmış olmasını sağlar.

## 1. RechLee İçin SOLID Uygulama Rehberi

- **S — Single Responsibility (Tek Sorumluluk):**
  - Controller yalnızca HTTP yönlendirme ve DTO dönüşümü yapar.
  - Her iş akışı kendi handler/servisine sahiptir (ör. `TogglePostLikeHandler`, `CreateReelHandler`, `FollowUserHandler`).
  - Dosya doğrulama (`IMediaValidator`) ile dosya kaydetme (`IMediaStorageService`) ayrı sınıflardır.
- **O — Open/Closed (Açık/Kapalı):**
  - Yeni medya depolama sağlayıcısı (Yerel Disk -> S3/Azure Blob) eklenirken Application kodu değişmez; yeni `IMediaStorageService` implementasyonu DI ile takılır.
  - Yeni medya türü doğrulayıcıları strateji deseni ile genişletilir.
- **L — Liskov Substitution (Liskov Yerine Geçebilirlik):**
  - Tüm `IMediaStorageService` veya repository implementasyonları arayüz sözleşmesinin ön/son koşullarını ve istisna davranışını birebir korur.
- **I — Interface Segregation (Arayüz Ayrımı):**
  - Tüm sistemi saran dev `ISocialMediaService` yerine küçük, odaklanmış arayüzler tanımla (`IPostService`, `IReactionService`, `IFollowService`, `IUserProfileService`).
- **D — Dependency Inversion (Bağımlılıkların Tersine Çevrilmesi):**
  - Üst seviye `Application` servisleri `DbContext` veya `FileStream` yerine `IApplicationDbContext`, `IMediaStorageService`, `ITokenService` soyutlamalarına bağımlıdır.

## 2. xUnit Test Piramidi

### A. Birim Testleri (`tests/RechLee.UnitTests`)
- **Kapsam:**
  - `Domain` iş kuralları (ör. kendi kendini takip edememe, maksimum caption/süre doğrulaması).
  - `Application` işleyicileri (mock/stub bağımlılıklarla veya hafif in-memory/test double ile).
  - `FluentValidation` doğrulayıcıları (`FluentValidation.TestHelper` — `TestValidate`).
  - `JwtTokenService` & parola/token yardımcı birimleri.
- **Standart:**
  - İsimlendirme: `MethodOrUseCase_Condition_ExpectedBehavior` (ör. `FollowUser_WhenFollowerEqualsFollowing_ThrowsBusinessRuleException`).
  - Yapı: Net `// Arrange`, `// Act`, `// Assert` bölümleri.
  - Testler birbirinden bağımsızdır; paylaşılan statik durum kullanılmaz.

### B. Entegrasyon Testleri (`tests/RechLee.IntegrationTests`)
- **Altyapı:** `WebApplicationFactory<Program>` + izole PostgreSQL test veritabanı (Testcontainers PostgreSQL veya test başına izole şema/veritabanı).
- **Öncelikli Uçtan Uca Senaryolar:**
  1. `Register -> Login -> Me` (ortak `Guid` PK'lı `ApplicationUser` + `UserProfile` uyumu) ve `Refresh Token` rotasyonu (+ iptal edilmiş token reuse reddi).
  2. `POST /api/v1/posts`: Geçerli fotoğraf yükleme, video + istemci `thumbnail` yükleme; video `thumbnail` eksikliğinde `400`, `.svg` veya sahte magic-byte yüklemesinde `400` yanıtı.
  3. `GET /api/v1/media/...`: `Range: bytes=0-1023` isteğinde `206 Partial Content` yanıtı.
  4. `feed=explore` vs `feed=following` (anonim kullanıcıya `401`), arama (`users/search`, `posts?q=`) ve cursor sayfalamada tekrarlayan/kayıp öğe olmaması.
  5. Beğeni, 1 seviye yanıtlı Yorum (yanıtın yanıtına `422`), Takip ve atomik sayaç tutarlılığı; Soft Delete edilen gönderi ve yorumların akış/listelerde görünmemesi.
  6. **IDOR testleri:** Üçüncü kullanıcının gönderi veya yorum silmesinde `403 Forbidden`; gönderi sahibinin kendi gönderisindeki başka bir kullanıcının yorumunu silmesinde `204 No Content`.

## 3. Doğrulama Adımları

1. `dotnet test --no-restore` (veya tam `dotnet test`) çalıştırarak tüm birim ve entegrasyon testlerinin %100 geçtiğini doğrula.
2. Hiçbir testte `[Fact(Skip = ...)]` bırakılmadığından ve gerçek assertion içerdiğinden emin ol.
