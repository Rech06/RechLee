---
name: api-ve-dto
description: >-
  RechLee RESTful API uç noktalarını, Request/Response record DTO kontratlarını,
  FluentValidation doğrulama kurallarını, feed sayfalama yapısını ve Swagger/OpenAPI
  dokümantasyonunu tasarlamak veya geliştirmek için bu beceriyi kullanın.
---

# RESTful API ve DTO Sözleşmeleri (RechLee)

Bu beceri, .NET 10 Web API katmanı, Next.js BFF katmanı ve Frontend arasındaki tüm HTTP uç noktalarının, DTO'ların ve doğrulama kurallarının tutarlı geliştirilmesini sağlar.

## 1. RESTful Uç Nokta Haritası (`/api/v1`)

| Alan | Metot & Yol | Yetki | Açıklama |
| :--- | :--- | :--- | :--- |
| Auth | `POST /api/v1/auth/register` | Public | Kullanıcı kaydı + JSON `AuthResponse` (`AccessToken`, `RefreshToken`) |
| Auth | `POST /api/v1/auth/login` | Public | Giriş + JSON `AuthResponse` |
| Auth | `POST /api/v1/auth/refresh` | Public | JSON gövdesiyle Refresh Token rotasyonu |
| Auth | `POST /api/v1/auth/logout` | Authorize | Aktif Refresh Token iptali |
| Auth | `GET /api/v1/auth/me` | Authorize | Oturum açmış kullanıcı özeti |
| Reels | `GET /api/v1/posts/reels` | Public/Opt.Auth | Dikey Reels akışı (`cursor`, `limit`) |
| Feed / Arama | `GET /api/v1/posts` | Public veya Authorize (`feed=following`) | `feed=explore` (varsayılan, public) veya `feed=following` (zorunlu Authorize), `q=` arama, `cursor`, `limit` |
| Gönderi | `GET /api/v1/posts/{id:guid}` | Public/Opt.Auth | Tekil gönderi detayı |
| Gönderi | `POST /api/v1/posts` | Authorize | `multipart/form-data` ile video/fotoğraf (`file`, video ise `thumbnail`, `caption`, `durationSeconds`) |
| Gönderi | `DELETE /api/v1/posts/{id:guid}` | Authorize (Owner) | Gönderiyi Soft Delete yap |
| Beğeni | `POST /api/v1/posts/{id:guid}/likes` | Authorize | Gönderi beğen (idempotent) |
| Beğeni | `DELETE /api/v1/posts/{id:guid}/likes` | Authorize | Beğeniyi geri al |
| Yorum | `GET /api/v1/posts/{id:guid}/comments` | Public | Root yorumlar + 1 seviye yanıtlar (sayfalı) |
| Yorum | `POST /api/v1/posts/{id:guid}/comments` | Authorize | Yorum veya 1 seviye yanıt (`ParentCommentId?`) ekle |
| Yorum | `DELETE /api/v1/comments/{commentId:guid}` | Authorize (`CommentOwner` veya `PostOwner`) | Yorumu Soft Delete yap |
| Kullanıcı | `GET /api/v1/users/search` | Public | Kullanıcı adı/görünen ad araması (`q`, `limit`) |
| Kullanıcı | `GET /api/v1/users/{username}` | Public/Opt.Auth | Profil özeti (takipçi/takip/gönderi sayısı, `IsFollowingByMe`) |
| Kullanıcı | `GET /api/v1/users/{username}/posts` | Public/Opt.Auth | Kullanıcının gönderi/Reels ızgarası (`mediaType?`, `cursor`, `limit`) |
| Kullanıcı | `GET /api/v1/users/{username}/followers` | Public/Opt.Auth | Kullanıcının takipçileri (sayfalı) |
| Kullanıcı | `GET /api/v1/users/{username}/following` | Public/Opt.Auth | Kullanıcının takip ettikleri (sayfalı) |
| Kullanıcı | `PUT /api/v1/users/me` | Authorize | Görünen ad, kullanıcı adı ve biyografi güncelleme |
| Kullanıcı | `PUT /api/v1/users/me/avatar` | Authorize | `multipart/form-data` ile profil fotoğrafı güncelleme (`<= 5 MB`) |
| Takip | `POST /api/v1/users/{userId:guid}/follow` | Authorize | Kullanıcıyı takip et (idempotent) |
| Takip | `DELETE /api/v1/users/{userId:guid}/follow` | Authorize | Takipten çık |
| Medya | `GET /api/v1/media/{bucket}/{fileName}` | Public | HTTP `206 Range` destekli güvenli medya/thumbnail sunumu |

> **MVP Kapsam Dışı:** `PATCH /api/v1/posts/{id}`, parola değiştirme ve yer işaretleri (`bookmarks`) mevcut MVP kapsamı dışındadır; talep gelmedikçe eklenmez.

## 2. DTO Tasarım Standartları

- **Entity sızdırma yasağı:** Tüm giriş ve çıkışlar `Application/DTOs` altındaki `sealed record` tipleriyle tanımlanır.
- **İsimlendirme:**
  - İstekler: `RegisterRequest`, `LoginRequest`, `RefreshTokenRequest`, `CreatePostRequest`, `CreateCommentRequest`, `UpdateProfileRequest`, `UpdateAvatarRequest`.
  - Yanıtlar: `AuthResponse`, `PostDto`, `ReelItemDto`, `CommentDto`, `CommentReplyDto`, `UserProfileDto`, `UserSummaryDto`.
- **Feed Öğesi (`PostDto` / `ReelItemDto`) temel alanları:**
  - `Id`, `MediaType` (`"ReelsVideo" | "Photo"`), `MediaUrl`, `ThumbnailUrl`, `Caption`, `DurationSeconds`, `CreatedAt`
  - `Author`: `{ Id, UserName, DisplayName, AvatarUrl, IsFollowingByMe }`
  - `Stats`: `{ LikeCount, CommentCount, IsLikedByMe }`
  - *(Not: `IsLikedByMe` ve `IsFollowingByMe`, oturum açmış kullanıcı varsa dolu, anonim istekte `false` döner.)*

## 3. Sayfalama Stratejisi

- **Reels, Keşfet ve Profil Izgarası:** `CursorPagedResponse<T>` kullan (`Items`, `NextCursor`, `HasMore`). Cursor olarak `(CreatedAt, Id)` bileşimi (Base64Url kodlu) kullanarak yeni gönderi eklendiğinde satır kaymasını (offset drift) önle.
- **Yorumlar, Arama, Takipçi/Takip Listeleri:** `CursorPagedResponse<T>` veya `PagedResponse<T>` kullan; `limit` değerini sunucuda sınırla (`Math.Clamp(limit, 1, 30)`).
- `GET /api/v1/posts?feed=following` anonim kullanıcı tarafından çağrılırsa `401 Unauthorized` dön.

## 4. FluentValidation, Medya Yükleme ve Swagger/OpenAPI

1. Her Request DTO için `AbstractValidator<T>` yaz:
   - `CreatePostRequestValidator`: `file` zorunlu (`.mp4`, `.webm`, `.jpg`, `.jpeg`, `.png`, `.webp`; `.svg` kesinlikle yasak), boyut sınırı (`Photo <= 10 MB`, `ReelsVideo <= 50 MB`), `ReelsVideo` yüklenirken istemci ilk-kare `thumbnail` görseli zorunlu (`.jpg`/`.png`/`.webp`, `<= 2 MB`), `Caption` maks 2200 karakter.
   - `CreateCommentRequestValidator`: `Content` boş değil ve maks 1000 karakter.
   - `UpdateAvatarRequestValidator`: `file` zorunlu (`.jpg`/`.png`/`.webp`, `<= 5 MB`).
2. Tüm Controller aksiyonlarına `[ProducesResponseType]` nitelikleri ekleyerek `200/201/204`, `400 (ValidationProblemDetails)`, `401`, `403`, `404`, `422` şemalarını Swagger UI'da görünür kıl.
3. Swagger yapılandırmasına `Bearer` JWT SecurityDefinition ve SecurityRequirement ekle.

## 5. Doğrulama Adımları

1. Swagger UI (`/swagger/v1/swagger.json`) üretiminin hatasız açıldığını kontrol et.
2. Geçersiz bir DTO veya eksik video thumbnail'i gönderildiğinde standart `400 ValidationProblemDetails` döndüğünü test et.
3. Frontend TypeScript tipleri ve BFF Route Handler'larının DTO alanlarıyla birebir eşleştiğini teyit et.
