---
name: clean-architecture
description: >-
  RechLee backend çözümü için .NET 10 Clean Architecture katman yapısını, tek yönlü
  bağımlılık grafiğini, PostgreSQL uyumlu sosyal medya Domain varlıklarını ve
  port/adapter sınırlarını kurmak veya denetlemek için bu beceriyi kullanın.
---

# Clean Architecture (.NET 10 — RechLee)

Bu beceri, **RechLee** C# / .NET 10 + **PostgreSQL** backend çözümünün Clean Architecture prensiplerine uygun kurulması ve sürdürülmesi için izlenecek adımları tanımlar.

## 1. Çözüm ve Klasör Yerleşimi

```text
backend/
├── RechLee.slnx (veya RechLee.sln)
├── src/
│   ├── RechLee.Domain/
│   │   ├── Common/           # BaseEntity, ISoftDeletable, DomainException
│   │   ├── Entities/         # UserProfile, Post, PostLike, Comment, Follow, RefreshToken
│   │   ├── Enums/            # MediaType (ReelsVideo, Photo)
│   │   └── Interfaces/       # IUnitOfWork, IDateTimeProvider
│   ├── RechLee.Application/
│   │   ├── Abstractions/     # IApplicationDbContext, IIdentityService, ITokenService, IMediaStorageService, ICurrentUserService
│   │   ├── Common/           # Result<T>, CursorPagedResponse<T>, PagedResponse<T>, Exceptions
│   │   ├── DTOs/             # Auth, Posts, Reels, Comments, Users, Follows
│   │   ├── Validators/       # FluentValidation AbstractValidator<T> sınıfları
│   │   └── Features/         # Auth, Posts, Reels, Likes, Comments, Follows, Users, Media
│   ├── RechLee.Infrastructure/
│   │   ├── Identity/         # ApplicationUser : IdentityUser<Guid>, IdentityService, JwtTokenService, CurrentUserService
│   │   ├── Persistence/      # RechLeeDbContext (Npgsql), Configurations/, Migrations/
│   │   └── Storage/          # LocalMediaStorageService, MagicByteMediaValidator
│   └── RechLee.API/
│       ├── Controllers/      # AuthController, PostsController, ReelsController, CommentsController, UsersController, MediaController
│       ├── Middleware/       # GlobalExceptionHandler
│       ├── Extensions/       # DependencyInjection, Swagger, RateLimiting, Cors
│       └── Program.cs
└── tests/
    ├── RechLee.UnitTests/
    └── RechLee.IntegrationTests/
```

## 2. Katı Bağımlılık Matrisi

| Katman | Referans Verebilir | Kesinlikle Yasak Olanlar |
| :--- | :--- | :--- |
| `RechLee.Domain` | *(Hiçbiri — saf .NET)* | EF Core, Npgsql, ASP.NET Core, Identity |
| `RechLee.Application` | `RechLee.Domain` | EF Core somut sağlayıcıları (`Npgsql`), Identity somut sınıfları, `HttpContext` |
| `RechLee.Infrastructure` | `RechLee.Application`, `RechLee.Domain` | `RechLee.API` |
| `RechLee.API` | `RechLee.Application`, `RechLee.Infrastructure` *(yalnızca DI kaydı için)* | Controller içinde doğrudan `RechLeeDbContext` veya iş mantığı |

## 3. `ApplicationUser` ve `UserProfile` Ortak `Guid` PK Deseni

`RechLee.Domain` hiçbir zaman `Microsoft.AspNetCore.Identity` paketine bağımlı olamaz. İki katman arasındaki kullanıcı uyumu şu sözleşmeyle sağlanır:
1. `Domain` içinde saf sosyal profil varlığı `UserProfile` yer alır: `Id` (`Guid`), `UserName`, `DisplayName`, `Bio`, `AvatarUrl`, `FollowerCount`, `FollowingCount`, `CreatedAt`.
2. `Infrastructure` içinde `ApplicationUser : IdentityUser<Guid>` yer alır; `Register` ve kullanıcı adı/profil güncelleme işlemleri **aynı veritabanı transaction'ı** içinde yürütülür ve `UserProfile.Id == ApplicationUser.Id` (1-1 ortak PK + FK) ile eşlenir.
3. `Post`, `PostLike`, `Comment`, `Follow` varlıkları `UserProfile` üzerinden ilişkilendirilir; böylece tüm sosyal medya akışı ve sorguları Identity'den bağımsız saf `Domain` kavramlarıyla çalışır.

## 4. Çekirdek Domain, Soft Delete ve Sayaç Kuralları

- **Public Hesaplar:** MVP kapsamında tüm kullanıcı hesapları ve gönderiler herkese açıktır (`Public`).
- **Soft Delete (`ISoftDeletable`):** `Post` ve `Comment` varlıkları `IsDeleted` (`bool`) ve `DeletedAt` (`DateTimeOffset?`) taşır; yalnızca sahip veya yetkili silmede işaretlenir, fiziksel medya temizliği arka plan/ayrı temizlik politikasına bırakılır.
- **Hard Delete (Kenar Tablolar):** `PostLike` ve `Follow` tekrarlanan beğeni/takip toggle'larında gereksiz tombstone şişmesi ve kısmi indeks karmaşası olmaması için fiziksel olarak silinir.
- **Post:** `MediaType` (`ReelsVideo` | `Photo`), `MediaUrl`, `ThumbnailUrl` (`ReelsVideo` için zorunlu), `Caption` (maks 2200 karakter), `DurationSeconds` (`ReelsVideo` için `> 0 && <= 180`, `Photo` için `null`), `LikeCount`, `CommentCount`.
- **Comment:** `ParentCommentId?` yalnızca root yoruma işaret edebilir (en fazla **1 seviye yanıt**; yanıtın yanıtı `BusinessRuleException` ile reddedilir). Silme yetkisi: `comment.AuthorId == currentUserId || post.AuthorId == currentUserId`.
- **Follow:** `FollowerId != FollowingId` kuralı Domain metodunda/yapıcısında zorlanır.
- **Atomik Sayaçlar:** `LikeCount`, `CommentCount`, `FollowerCount`, `FollowingCount` değerleri DB transaction içinde atomik güncellenir ve `CHECK (>= 0)` kısıtıyla korunur.

## 5. Doğrulama Adımları

1. Tüm `.csproj` dosyalarında `<ProjectReference>` yönlerinin tabloya uyduğunu doğrula.
2. `RechLee.Domain.csproj` ve `RechLee.Application.csproj` içinde EF Core/Identity/HTTP NuGet paketi olmadığını kontrol et.
3. `dotnet build` çalıştırarak sıfır derleme hatası ve sıfır döngüsel bağımlılık gör.
