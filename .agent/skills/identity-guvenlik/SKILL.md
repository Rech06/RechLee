---
name: identity-guvenlik
description: >-
  RechLee platformunda ASP.NET Core Identity, JWT Access/Refresh Token rotasyonu,
  Next.js BFF HttpOnly cookie oturum köprüsü, IDOR/sahiplik kontrolleri, medya yükleme
  güvenliği, CORS ve Rate Limiting kurulumunu yapmak için bu beceriyi kullanın.
---

# Kimlik Doğrulama ve Uygulama Güvenliği (RechLee)

Bu beceri, **RechLee** için güvenli kimlik yönetimi, yetkilendirme ve medya yükleme standartlarını belirler.

## 1. ASP.NET Core Identity ve Parola Politikası

- Kimlik varlığı `ApplicationUser : IdentityUser<Guid>` olarak `Infrastructure` katmanında tanımlanır ve `UserProfile` ile aynı `Guid` PK üzerinden 1-1 eşlenir.
- Parola kuralları: en az 8 karakter, büyük/küçük harf, rakam ve özel karakter gereksinimleri açıkça yapılandırılır.
- Kaba kuvvet saldırılarına karşı `Lockout` etkinleştirilir (`MaxFailedAccessAttempts = 5`, `DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15)`).
- E-posta ve kullanıcı adı benzersizliği (`RequireUniqueEmail = true`) sağlanır.

## 2. JWT + Next.js BFF Proxy (`HttpOnly` Cookie) Mimarisi

1. **Backend Token Sözleşmesi (JSON):**
   - Backend `/api/v1/auth/login`, `/register`, `/refresh` uç noktalarından `AuthResponse` (`AccessToken`, `RefreshToken`, `ExpiresAt`, `User`) JSON gövdesi döner; böylece Swagger ve entegrasyon testleri standart Bearer akışıyla kolayca çalışır.
   - **Access Token:** Kısa ömürlü (`15 dakika`), `sub`, `unique_name`, `jti` claim'leri ve `ClockSkew = TimeSpan.Zero`.
   - **Refresh Token:** `RandomNumberGenerator.GetBytes(64)` ile üretilir, veritabanında yalnızca `SHA-256` hash (`TokenHash`) olarak tutulur. Her yenilemede rotasyon yapılır; iptal edilmiş token tekrar kullanılırsa token ailesi iptal edilir.
   - İmza anahtarı en az 256-bit olmalı ve yalnızca `user-secrets` / ortam değişkenlerinden okunmalıdır.
2. **Frontend BFF Katmanı (Next.js Route Handlers):**
   - Tarayıcı JavaScript'i **asla** `AccessToken` veya `RefreshToken` değerlerini `localStorage`, `sessionStorage` ya da okunabilir cookie'de tutmaz.
   - Next.js BFF uç noktaları (`/api/auth/login`, `/api/auth/register`, `/api/auth/refresh`, `/api/auth/logout`, `/api/proxy/[...path]`) tokenları `HttpOnly`, `Secure`, `SameSite=Lax` cookie olarak tarayıcıya yazar ve Backend isteklerine sunucu tarafında `Authorization: Bearer <token>` başlığı ekler.
   - BFF tarafında `401` alındığında bir kez `/api/v1/auth/refresh` denenir, yeni cookie'ler yazılır; başarısız olursa cookie'ler temizlenir.

## 3. Yetkilendirme ve IDOR Koruması

- İşlem yapan kullanıcı kimliği **her zaman** sunucudaki `ICurrentUserService` (JWT `ClaimTypes.NameIdentifier` / `sub`) üzerinden alınır; HTTP gövdesinden gelen `userId` alanına asla güvenilmez.
- **Gönderi Silme (`DELETE /api/v1/posts/{id}`):** Yalnızca `post.AuthorId == CurrentUserId` ise izin verilir; aksi durumda `403 Forbidden` (`ForbiddenException`).
- **Yorum Silme (`DELETE /api/v1/comments/{commentId}`):** `comment.AuthorId == CurrentUserId || post.AuthorId == CurrentUserId` (yorum sahibi veya gönderi sahibi) ise izin verilir; üçüncü kişilere `403 Forbidden` dönülür.
- **Profil / Avatar Güncelleme:** Yalnızca `CurrentUserId` profili güncellenir.
- **Takip Edilenler Akışı (`GET /api/v1/posts?feed=following`):** Anonim isteklerde `401 Unauthorized` dönülür.

## 4. Medya Yükleme ve HTTP `206 Range` Sunum Güvenliği

- Yalnızca dosya uzantısına veya `Content-Type` başlığına güvenme; **dosya imzasını (magic bytes)** doğrula:
  - Fotoğraf / Thumbnail / Avatar: JPEG (`FF D8 FF`), PNG (`89 50 4E 47`), WebP (`RIFF....WEBP`). **`.svg` yüklemesi Stored XSS riski nedeniyle kesinlikle yasaktır.**
  - Video: MP4 (`ftyp` box), WebM (`1A 45 DF A3`).
- Dosyalar `wwwroot` dışında izole bir depolama dizinine yalnızca `Guid.NewGuid()` + doğrulanmış uzantıyla yazılır (Path Traversal koruması).
- Medya sunumu (`GET /api/v1/media/{bucket}/{fileName}`) dosya adı doğrulaması (`Path.GetFileName` + whitelist regex), `X-Content-Type-Options: nosniff`, güvenli `Content-Type` ve video akışı için **HTTP `206 Partial Content` (`enableRangeProcessing: true`)** desteğiyle yapılır.
- Yükleme boyutları hem Kestrel/Multipart form limitlerinde (`[RequestSizeLimit]`) hem FluentValidation içinde sınırlandırılır.

## 5. CORS ve Rate Limiting

- CORS yalnızca tanımlı Next.js origin adreslerine (`AllowedOrigins`) izin verir (`AllowAnyOrigin()` + `AllowCredentials()` yasak).
- Rate Limiting (.NET `AddRateLimiter`):
  - `auth` politikası (`/login`, `/register`, `/refresh`): sıkı IP tabanlı sınır (örn. dakikada 10 istek).
  - `write` politikası (gönderi yükleme, yorum, beğeni, takip, avatar): kullanıcı/IP bazlı kötüye kullanım önleme.

## 6. Doğrulama Adımları

1. Kaynak kodda hardcoded `Jwt:Key`, parola veya PostgreSQL connection string olmadığını doğrula.
2. Üçüncü bir kullanıcının gönderi veya yorum silme isteğinin `403`, gönderi sahibinin kendi gönderisindeki yorumu silmesinin `204` döndüğünü test et.
3. `.svg` veya sahte uzantılı yüklemelerin reddedildiğini ve video `Range: bytes=0-1023` isteğinin `206 Partial Content` döndüğünü test et.
