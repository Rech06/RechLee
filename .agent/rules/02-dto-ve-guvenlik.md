---
trigger: always_on
description: RechLee DTO sınırı, FluentValidation, Identity/JWT + BFF oturum güvenliği, IDOR koruması ve medya yükleme güvenlik kuralları.
---

# 02 — DTO Sınırı ve Güvenlik Kuralları

## 1. Kesin DTO Sınırı ve Doğrulama
- Domain veya EF Core Entity sınıfları **asla** Controller parametrelerinde alınamaz ve API yanıtı olarak dışarı döndürülemez. Tüm giriş/çıkışlar `RechLee.Application` içindeki immutable `record` DTO'lar üzerinden yapılır.
- Her yazma/güncelleme Request DTO'su için `FluentValidation` (`AbstractValidator<T>`) sınıfı zorunludur. Boş alan, uzunluk, format ve medya sınırları doğrulama katmanında reddedilir.
- Kullanıcıdan alınan hiçbir ham metin (yorum, biyografi, caption) güvenli temizleme/kaçış olmadan HTML olarak işlenmez.

## 2. Kimlik Doğrulama, Yetkilendirme ve IDOR Koruması
- Tüm yazma ve kullanıcıya özel uç noktalar (`feed=following` dahil) `[Authorize]` ile korunur; yalnızca açıkça anonim erişime açık okuma/giriş uç noktaları (`register`, `login`, `refresh`, `feed=explore`, public profil/yorum okuma) `[AllowAnonymous]` taşır.
- **Sahiplik (IDOR) Kuralı:** İşlem yapan kullanıcının kimliği **yalnızca** doğrulanmış JWT token içindeki `sub`/`NameIdentifier` claim'inden (`ICurrentUserService`) okunur; istek gövdesinden gelen `userId` alanına asla güvenilmez.
  - Gönderi silme / profil güncelleme: `AuthorId == CurrentUserId` değilse `403 Forbidden`.
  - Yorum silme: Yalnızca yorum sahibi **veya** ilgili gönderinin sahibi (`comment.AuthorId == CurrentUserId || post.AuthorId == CurrentUserId`) silebilir; aksi durumda `403 Forbidden`.
- **JWT, Refresh Token & BFF:** Access Token kısa ömürlü (`<= 15 dk`), `ClockSkew = TimeSpan.Zero` ile doğrulanır. Refresh Token'lar veritabanında yalnızca `SHA-256` hash olarak tutulur ve her kullanımda döndürülür (rotation); iptal edilmiş token tekrar kullanılırsa token ailesi iptal edilir. Next.js tarafında tokenlar `localStorage`/`sessionStorage` içine yazılmaz; BFF Route Handler'larca `HttpOnly`, `Secure`, `SameSite=Lax` cookie'de saklanır.

## 3. Gizli Bilgiler, Yükleme ve Ağ Güvenliği
- JWT imzalama anahtarı, PostgreSQL bağlantı dizeleri ve API sırları asla kaynak kodda veya Git'e giren `appsettings.json` dosyalarında saklanmaz; `dotnet user-secrets` ve ortam değişkenleri kullanılır.
- Loglara ve istemci hatalarına parola, Access/Refresh Token veya dahili sistem bilgisi yazılmaz.
- **Medya Yükleme & Sunum:** Dosya uzantısı + `Content-Type` + gerçek dosya imzası (**magic bytes**) doğrulanır. **`.svg` yüklemesi Stored XSS nedeniyle yasaktır.** Boyut sınırları: `Photo <= 10 MB`, `ReelsVideo <= 50 MB`, video `Thumbnail <= 2 MB`, `Avatar <= 5 MB`. Dosyalar `wwwroot` dışında `Guid` tabanlı rastgele adla saklanır ve `X-Content-Type-Options: nosniff` + `206 Range` desteğiyle sunulur.
- **CORS & Rate Limiting:** `AllowAnyOrigin()` ile `AllowCredentials()` birlikte kullanılamaz; CORS yalnızca tanımlı frontend/BFF origin'lerine izin verir. Auth ve yazma uç noktalarında Rate Limiting zorunludur.
