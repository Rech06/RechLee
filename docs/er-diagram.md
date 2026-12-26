# RechLee — Veritabanı ER Diyagramı ve Şema Referansı (PostgreSQL)

Bu belge, `src/RechLee.Domain/Entities/*.cs`, `src/RechLee.Infrastructure/Identity/AppUser.cs`, `src/RechLee.Infrastructure/Persistence/AppDbContext.cs` ve `src/RechLee.Infrastructure/Persistence/Configurations/*.cs` dosyalarındaki gerçek EF Core / PostgreSQL (`Npgsql`) model yapılandırmalarına birebir dayanmaktadır.

---

## 1. Varlık-İlişki Diyagramı (`erDiagram`)

```mermaid
erDiagram
    AspNetUsers {
        uuid Id PK "Primary key"
        varchar UserName "Max 256"
        varchar NormalizedUserName UK "Max 256, unique"
        varchar Email "Max 256"
        varchar NormalizedEmail "Max 256, indexed"
        boolean EmailConfirmed "Identity flag"
        text PasswordHash "Identity hash"
        text SecurityStamp "Identity stamp"
        text ConcurrencyStamp "Optimistic concurrency"
        text PhoneNumber "Nullable"
        boolean PhoneNumberConfirmed "Identity flag"
        boolean TwoFactorEnabled "Identity flag"
        timestamptz LockoutEnd "Nullable UTC"
        boolean LockoutEnabled "Brute-force protection"
        int AccessFailedCount "Max 5 attempts"
    }

    AspNetRoles {
        uuid Id PK "Primary key"
        varchar Name "Max 256, Admin or User"
        varchar NormalizedName UK "Max 256, unique"
        text ConcurrencyStamp "Optimistic concurrency"
    }

    AspNetUserRoles {
        uuid UserId PK "Composite PK and FK to AspNetUsers"
        uuid RoleId PK "Composite PK and FK to AspNetRoles"
    }

    UserProfiles {
        uuid Id PK "Shared PK and FK to AspNetUsers"
        varchar UserName UK "Max 50, not null, unique"
        varchar DisplayName "Max 100, not null"
        varchar Bio "Max 500, nullable"
        varchar AvatarUrl "Max 500, nullable"
        int FollowerCount "Default 0, non-negative"
        int FollowingCount "Default 0, non-negative"
        timestamptz CreatedAt "UTC not null"
        timestamptz UpdatedAt "UTC nullable"
        boolean IsDeleted "Soft delete, default false"
        timestamptz DeletedAt "UTC nullable"
    }

    Posts {
        uuid Id PK "ValueGeneratedNever"
        uuid AuthorId FK "FK to UserProfiles.Id"
        int MediaType "1 ReelsVideo, 2 Photo"
        varchar MediaUrl "Max 500, not null"
        varchar ThumbnailUrl "Max 500, required for ReelsVideo"
        varchar Caption "Max 2200, nullable"
        int DurationSeconds "1 to 180 for ReelsVideo, null for Photo"
        int LikeCount "Default 0, non-negative"
        int CommentCount "Default 0, non-negative"
        timestamptz CreatedAt "UTC not null"
        timestamptz UpdatedAt "UTC nullable"
        boolean IsDeleted "Soft delete, default false"
        timestamptz DeletedAt "UTC nullable"
    }

    Likes {
        uuid Id PK "Hard delete entity"
        uuid PostId FK "FK to Posts.Id"
        uuid UserId FK "FK to UserProfiles.Id"
        timestamptz CreatedAt "UTC not null"
        timestamptz UpdatedAt "UTC nullable"
    }

    Comments {
        uuid Id PK "ValueGeneratedNever"
        uuid PostId FK "FK to Posts.Id"
        uuid AuthorId FK "FK to UserProfiles.Id"
        uuid ParentCommentId FK "Nullable self-FK, max 1 level"
        varchar Content "Max 1000, not null"
        timestamptz CreatedAt "UTC not null"
        timestamptz UpdatedAt "UTC nullable"
        boolean IsDeleted "Soft delete, default false"
        timestamptz DeletedAt "UTC nullable"
    }

    Follows {
        uuid Id PK "Hard delete entity"
        uuid FollowerId FK "FK to UserProfiles.Id"
        uuid FollowingId FK "FK to UserProfiles.Id"
        timestamptz CreatedAt "UTC not null"
        timestamptz UpdatedAt "UTC nullable"
    }

    RefreshTokens {
        uuid Id PK "ValueGeneratedNever"
        uuid UserId FK "FK to AspNetUsers.Id"
        varchar TokenHash UK "Max 128, SHA-256 unique"
        uuid TokenFamilyId "Rotation family ID"
        timestamptz ExpiresAt "UTC not null"
        timestamptz RevokedAt "UTC nullable"
        varchar ReplacedByTokenHash "Max 128, nullable"
        timestamptz CreatedAt "UTC not null"
        timestamptz UpdatedAt "UTC nullable"
    }

    AspNetUsers ||--o{ AspNetUserRoles : "has"
    AspNetRoles ||--o{ AspNetUserRoles : "assigned to"
    AspNetUsers ||--o| UserProfiles : "1-1 shared Guid PK"
    AspNetUsers ||--o{ RefreshTokens : "owns"
    UserProfiles ||--o{ Posts : "authors"
    Posts ||--o{ Likes : "receives"
    UserProfiles ||--o{ Likes : "gives"
    Posts ||--o{ Comments : "has"
    UserProfiles ||--o{ Comments : "writes"
    Comments |o--o{ Comments : "1-level reply parent"
    UserProfiles ||--o{ Follows : "follower"
    UserProfiles ||--o{ Follows : "following"
```

---

## 2. Tablo, Sütun, Anahtar ve Maksimum Uzunluk Özeti

### 2.1. Identity Tabloları (`IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>`)

| Tablo | Varlık / Tip | Birincil Anahtar (PK) | Yabancı Anahtarlar (FK) | Öne Çıkan Sütunlar & Uzunluklar | Açıklama |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `AspNetUsers` | `AppUser : IdentityUser<Guid>` | `Id` (`uuid`) | — | `UserName` (`varchar(256)`), `NormalizedUserName` (`varchar(256)`, `UK`), `Email` (`varchar(256)`), `NormalizedEmail` (`varchar(256)`), `PasswordHash`, `LockoutEnd`, `AccessFailedCount` | Kimlik doğrulama ve parola kilitleme verileri (`MaxFailedAccessAttempts = 5`, `DefaultLockoutTimeSpan = 15 dk`, `RequireUniqueEmail = true`). |
| `AspNetRoles` | `IdentityRole<Guid>` | `Id` (`uuid`) | — | `Name` (`varchar(256)`), `NormalizedName` (`varchar(256)`, `UK`), `ConcurrencyStamp` | Sistem rolleri (`Admin`, `User`). |
| `AspNetUserRoles` | `IdentityUserRole<Guid>` | `(UserId, RoleId)` (`uuid`, bileşik PK) | `UserId -> AspNetUsers.Id`, `RoleId -> AspNetRoles.Id` | — | Kullanıcı–Rol çoka-çok eşleme tablosu (Identity varsayılan `Cascade` silme davranışı). |

> **Not:** `IdentityDbContext` ayrıca standart Identity yardımcı tablolarını (`AspNetUserClaims`, `AspNetUserLogins`, `AspNetUserTokens`, `AspNetRoleClaims`) oluşturur; uygulama alan varlıkları doğrudan `AspNetUsers`, `AspNetRoles` ve `AspNetUserRoles` ile etkileşir.

### 2.2. Uygulama Alan (Domain) Tabloları

| Tablo | Varlık | PK | FK | UK / Benzersiz İndeks | Sütun Uzunlukları (`HasMaxLength`) | Notlar |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `UserProfiles` | `UserProfile` | `Id` (`uuid`, `ValueGeneratedNever`) | `Id -> AspNetUsers.Id` (1-1 ortak PK) | `IX_UserProfiles_UserName` (`UserName`) | `UserName`: **50** (zorunlu)<br>`DisplayName`: **100** (zorunlu)<br>`Bio`: **500** (nullable)<br>`AvatarUrl`: **500** (nullable) | `AppUser` ile aynı `Guid` PK'yı paylaşır; kayıt ve kullanıcı adı güncellemeleri atomik transaction içinde yapılır. |
| `Posts` | `Post` | `Id` (`uuid`, `ValueGeneratedNever`) | `AuthorId -> UserProfiles.Id` | — | `MediaUrl`: **500** (zorunlu)<br>`ThumbnailUrl`: **500** (nullable; `ReelsVideo` için zorunlu)<br>`Caption`: **2200** (nullable) | `MediaType` (`int`): `1 = ReelsVideo`, `2 = Photo`. `DurationSeconds`: `ReelsVideo` için `1..180`, `Photo` için `null`. |
| `Likes` | `Like` | `Id` (`uuid`, `ValueGeneratedNever`) | `PostId -> Posts.Id`<br>`UserId -> UserProfiles.Id` | `IX_Likes_PostId_UserId` (`PostId`, `UserId`) | Metin sütunu yok | Hard Delete; idempotent beğen/geri al işlemleri için benzersiz bileşik indeks taşır. |
| `Comments` | `Comment` | `Id` (`uuid`, `ValueGeneratedNever`) | `PostId -> Posts.Id`<br>`AuthorId -> UserProfiles.Id`<br>`ParentCommentId -> Comments.Id` (nullable) | — | `Content`: **1000** (zorunlu) | En fazla 1 seviye yanıt derinliği (`ParentCommentId` yalnızca kök yoruma işaret edebilir). |
| `Follows` | `Follow` | `Id` (`uuid`, `ValueGeneratedNever`) | `FollowerId -> UserProfiles.Id`<br>`FollowingId -> UserProfiles.Id` | `IX_Follows_FollowerId_FollowingId` (`FollowerId`, `FollowingId`) | Metin sütunu yok | Hard Delete; self-follow `CK_Follows_NoSelfFollow` ve Domain kuralıyla engellenir. |
| `RefreshTokens` | `RefreshToken` | `Id` (`uuid`, `ValueGeneratedNever`) | `UserId -> AspNetUsers.Id` | `IX_RefreshTokens_TokenHash` (`TokenHash`) | `TokenHash`: **128** (zorunlu)<br>`ReplacedByTokenHash`: **128** (nullable) | Ham token saklanmaz; yalnızca `SHA-256` özet tutulur. `IsRevoked` C# hesaplanan özelliğidir (`RevokedAt.HasValue`). |

---

## 3. Silme Stratejisi: Soft Delete vs. Hard Delete & Global Query Filter (`10622` Koruması)

| Tablo | Silme Politikası | Denetim Alanları | EF Core Global Query Filter | Açıklama ve `10622` Koruması |
| :--- | :--- | :--- | :--- | :--- |
| `UserProfiles` | **Soft Delete** (`SoftDeletableEntity`) | `IsDeleted` (`bool`, default `false`), `DeletedAt` (`timestamptz?`) | `!x.IsDeleted` | Kullanıcı profili silindiğinde fiziksel kayıt korunur; tüm aktif sorgulardan otomatik gizlenir. |
| `Posts` | **Soft Delete** (`SoftDeletableEntity`) | `IsDeleted` (`bool`, default `false`), `DeletedAt` (`timestamptz?`) | `!x.IsDeleted` | Gönderi sahibi veya `Admin` moderasyon silmesinde işaretlenir. |
| `Comments` | **Soft Delete** (`SoftDeletableEntity`) | `IsDeleted` (`bool`, default `false`), `DeletedAt` (`timestamptz?`) | `!x.IsDeleted` | Yorum sahibi veya gönderi sahibi silebilir; kök yorum silindiğinde aktif 1. seviye yanıtları da transaction içinde soft-delete edilir. |
| `Likes` | **Hard Delete** (`BaseEntity`) | — | `!x.Post.IsDeleted && !x.User.IsDeleted` | Tekrarlanan beğeni toggle'larında tombstone şişmesini önlemek için fiziksel silinir. İlişkili `Post` ve `User` soft-delete filtrelerine uyumlu query filter tanımlanarak EF Core `10622` (`PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning`) uyarısı ve tutarsız join sonuçları engellenir. |
| `Follows` | **Hard Delete** (`BaseEntity`) | — | `!x.Follower.IsDeleted && !x.Following.IsDeleted` | Takip/takipten çıkma işlemlerinde fiziksel silinir. `Follower` ve `Following` soft-delete filtrelerine uyumlu query filter ile `10622` koruması sağlanır. |
| `RefreshTokens` | **İptal / Rotasyon** (`BaseEntity`) | `RevokedAt` (`timestamptz?`), `ReplacedByTokenHash` | *(Yok — `AppUser` soft-delete değildir)* | Yeniden kullanım tespitinde `TokenFamilyId` altındaki tüm aktif tokenlar `RevokedAt` ile iptal edilir. |

---

## 4. `DeleteBehavior.Restrict` Kuralları

Çoklu kaskad silme yollarını (multiple cascade paths), yanlışlıkla toplu veri kaybını ve döngüsel silme bağımlılıklarını önlemek için tüm Domain yabancı anahtar ilişkilerinde **`DeleteBehavior.Restrict`** zorunlu tutulmuştur:

| Bağımlı Tablo (FK) | Hedef Tablo (Principal) | Yapılandırma Dosyası | Silme Davranışı |
| :--- | :--- | :--- | :--- |
| `UserProfiles.Id` | `AspNetUsers.Id` | `AppUserConfiguration` | `DeleteBehavior.Restrict` |
| `Posts.AuthorId` | `UserProfiles.Id` | `PostConfiguration` | `DeleteBehavior.Restrict` |
| `Likes.PostId` | `Posts.Id` | `LikeConfiguration` | `DeleteBehavior.Restrict` |
| `Likes.UserId` | `UserProfiles.Id` | `LikeConfiguration` | `DeleteBehavior.Restrict` |
| `Comments.PostId` | `Posts.Id` | `CommentConfiguration` | `DeleteBehavior.Restrict` |
| `Comments.AuthorId` | `UserProfiles.Id` | `CommentConfiguration` | `DeleteBehavior.Restrict` |
| `Comments.ParentCommentId` | `Comments.Id` | `CommentConfiguration` | `DeleteBehavior.Restrict` |
| `Follows.FollowerId` | `UserProfiles.Id` | `FollowConfiguration` | `DeleteBehavior.Restrict` |
| `Follows.FollowingId` | `UserProfiles.Id` | `FollowConfiguration` | `DeleteBehavior.Restrict` |
| `RefreshTokens.UserId` | `AspNetUsers.Id` | `RefreshTokenConfiguration` | `DeleteBehavior.Restrict` |

---

## 5. Veritabanı `CHECK` Kısıtları

| Tablo | Kısıt Adı | PostgreSQL İfadesi | Amaç |
| :--- | :--- | :--- | :--- |
| `UserProfiles` | `CK_UserProfiles_FollowerCount_NonNegative` | `"FollowerCount" >= 0` | Takipçi sayacının negatif değer almasını DB düzeyinde engeller. |
| `UserProfiles` | `CK_UserProfiles_FollowingCount_NonNegative` | `"FollowingCount" >= 0` | Takip edilen sayacının negatif değer almasını DB düzeyinde engeller. |
| `Posts` | `CK_Posts_LikeCount_NonNegative` | `"LikeCount" >= 0` | Beğeni sayacının negatif değer almasını DB düzeyinde engeller. |
| `Posts` | `CK_Posts_CommentCount_NonNegative` | `"CommentCount" >= 0` | Yorum sayacının negatif değer almasını DB düzeyinde engeller. |
| `Follows` | `CK_Follows_NoSelfFollow` | `"FollowerId" <> "FollowingId"` | Kullanıcının kendini takip etmesini DB düzeyinde engeller. |

---

## 6. Benzersiz (Unique), Kısmi (Partial) ve Sıralı (Descending) İndeksler

| İndeks Adı | Tablo | Sütunlar ve Sıralama | Tür / Kısmi Filtre (`HasFilter`) | Kullanım Amacı |
| :--- | :--- | :--- | :--- | :--- |
| `IX_UserProfiles_UserName` | `UserProfiles` | `UserName` (`ASC`) | `UNIQUE` | Kullanıcı adı benzersizliği ve `@username` profil çözümleme. |
| `IX_Posts_CreatedAt_Id_Active` | `Posts` | `CreatedAt DESC, Id DESC` | Partial: `WHERE "IsDeleted" = false` | Keşfet ve Takip Edilenler akışında keyset / cursor sayfalama (`offset drift` olmadan). |
| `IX_Posts_AuthorId_CreatedAt_Active` | `Posts` | `AuthorId ASC, CreatedAt DESC` | Partial: `WHERE "IsDeleted" = false` | Profil gönderi ızgarası ve takip edilen yazarların akış sorguları. |
| `IX_Posts_MediaType_CreatedAt_Active` | `Posts` | `MediaType ASC, CreatedAt DESC` | Partial: `WHERE "IsDeleted" = false` | Dikey Reels (`MediaType = 1`) ve Fotoğraf (`MediaType = 2`) filtreli akışlar. |
| `IX_Likes_PostId_UserId` | `Likes` | `PostId ASC, UserId ASC` | `UNIQUE` | Bir kullanıcının aynı gönderiyi birden fazla kez beğenmesini önler ve `IsLikedByMe` kontrolünü hızlandırır. |
| `IX_Comments_PostId_CreatedAt_Active` | `Comments` | `PostId ASC, CreatedAt ASC` | Partial: `WHERE "IsDeleted" = false` | Gönderiye ait aktif yorumların kronolojik cursor sayfalaması. |
| `IX_Comments_ParentCommentId` | `Comments` | `ParentCommentId ASC` | Standart | Kök yorumlara bağlı 1. seviye yanıtların hızlı yüklenmesi ve toplu soft-delete işlemi. |
| `IX_Follows_FollowerId_FollowingId` | `Follows` | `FollowerId ASC, FollowingId ASC` | `UNIQUE` | Çift takip kaydını engeller ve `IsFollowingByMe` / takip akışı sorgularını hızlandırır. |
| `IX_RefreshTokens_TokenHash` | `RefreshTokens` | `TokenHash ASC` | `UNIQUE` | SHA-256 token doğrulama ve rotasyon aramaları. |
| `IX_RefreshTokens_TokenFamilyId` | `RefreshTokens` | `TokenFamilyId ASC` | Standart | İptal edilmiş token tekrar kullanıldığında tüm aileyi tek sorguda iptal etme. |
| `IX_RefreshTokens_UserId` | `RefreshTokens` | `UserId ASC` | Standart | Kullanıcı bazlı aktif oturum / token sorguları. |
