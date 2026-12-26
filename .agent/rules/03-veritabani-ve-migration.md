---
trigger: always_on
description: RechLee PostgreSQL EF Core DbContext, IEntityTypeConfiguration, Soft Delete, indeksler ve migration kuralları.
---

# 03 — Veritabanı ve Migration Kuralları (PostgreSQL)

## 1. PostgreSQL & EF Core Yapılandırma Düzeni
- Veritabanı motoru **PostgreSQL (`Npgsql.EntityFrameworkCore.PostgreSQL`)** olarak sabitlenmiştir; `DateTimeOffset` sütunları `timestamptz` (UTC `DateTimeOffset.UtcNow`) olarak tutulur.
- `RechLeeDbContext` yalnızca `DbSet<T>` tanımlarını ve `modelBuilder.ApplyConfigurationsFromAssembly(...)` çağrısını içerir; sütun, uzunluk, ilişki ve indeks kuralları her varlık için ayrı `IEntityTypeConfiguration<T>` sınıfında yazılır.
- Tüm birincil anahtarlar `Guid` tipindedir. `ApplicationUser` (`IdentityUser<Guid>`) ile `UserProfile` aynı `Guid` PK üzerinden 1-1 eşlenir ve kullanıcı kaydı/adı güncellemesi atomik transaction içinde yapılır.
- Her string sütun için açık `HasMaxLength(...)` sınırı tanımlanır (`UserName`, `Caption`, `Comment.Content`, `MediaUrl`, `ThumbnailUrl`).

## 2. Soft Delete, İlişki Bütünlüğü ve İndeksler
- **Soft Delete (`Post` & `Comment`):** `IsDeleted` (`bool`) ve `DeletedAt` (`DateTimeOffset?`) sütunları ile Global Query Filter (`!x.IsDeleted`) zorunludur.
- **Hard Delete (`PostLike` & `Follow`):** Tekrarlanan beğeni/takip toggle'ları için fiziksel silme kullanılır:
  - `PostLike`: `(PostId, UserId)` üzerinde **benzersiz bileşik indeks** (`IsUnique()`).
  - `Follow`: `(FollowerId, FollowingId)` üzerinde **benzersiz bileşik indeks** (`IsUnique()`); `FollowerId != FollowingId` hem uygulama hem DB `CHECK` kısıtı ile engellenir.
- **Yorum Yanıt Hiyerarşisi & Silme:** `Comment.ParentCommentId` kendi kendine `DeleteBehavior.Restrict` ile bağlanır ve yalnızca root yorumlara (1 seviye) yanıt verilebilir. `Follow` ve `Comment` ilişkilerinde kaskad silme döngüleri `DeleteBehavior.Restrict` ile önlenir.
- **Sayaç Bütünlüğü:** `Post.LikeCount`, `Post.CommentCount`, `UserProfile.FollowerCount`, `UserProfile.FollowingCount` atomik DB güncellemesiyle korunur ve `CHECK (>= 0)` kısıtı taşır.
- **Zorunlu Kısmi & Bileşik İndeksler:**
  - `Post(CreatedAt DESC, Id DESC)` (`WHERE "IsDeleted" = false`)
  - `Post(AuthorId, CreatedAt DESC)` (`WHERE "IsDeleted" = false`)
  - `Post(MediaType, CreatedAt DESC)` (`WHERE "IsDeleted" = false`)
  - `Comment(PostId, CreatedAt)` (`WHERE "IsDeleted" = false`) ve `Comment(ParentCommentId)`
  - `RefreshToken(TokenHash)` benzersiz indeks.

## 3. Sorgu Performansı ve N+1 Koruması
- Salt okunur listeleme ve detay sorgularında `.AsNoTracking()` kullanımı zorunludur.
- Lazy loading kesinlikle kapalı tutulur (`UseLazyLoadingProxies` yasaktır).
- Feed, keşfet, arama ve profil sorgularında tam entity grafiği yerine `.Select(...)` ile doğrudan DTO projeksiyonu yapılır; döngü içinde veritabanı sorgusu (N+1) yasaktır.
- Sınırsız `.ToListAsync()` yasaktır; her liste sorgusu sunucu tarafında sınırlandırılmış sayfalama (`Take(limit)` veya cursor sayfalama) uygular.

## 4. Migration Disiplini
- Veritabanı şema değişiklikleri yalnızca `dotnet ef migrations add <AnlamliIsim>` komutuyla üretilir; üretilmiş geçmiş migration dosyaları sonradan elle değiştirilmez.
- Veri kaybı riski taşıyan (`DropColumn`, `DropTable`) migration işlemleri öncesi açık etki notu eklenir.
- Uygulama başlangıcında üretim ortamında otomatik `Database.Migrate()` yerine kontrollü migration adımı tercih edilir.
