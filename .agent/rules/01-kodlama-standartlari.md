---
trigger: always_on
description: RechLee Backend (C# / .NET 10) ve Frontend (TypeScript / Next.js) genel kodlama, adlandırma, async ve temiz kod standartları.
---

# 01 — Kodlama Standartları

## 1. C# / .NET 10 Standartları
- Tüm `.cs` dosyalarında **file-scoped namespace** (`namespace RechLee.Application.Posts;`) ve `<Nullable>enable</Nullable>` zorunludur.
- İsimlendirme: Sınıflar, metotlar, property'ler ve sabitler `PascalCase`; yerel değişken ve parametreler `camelCase`; private alanlar `_camelCase`; arayüzler `I` ön ekiyle (`ITokenService`) yazılır.
- Kalıtıma açık tasarlanmayan somut servis, validator ve DTO sınıfları `sealed` işaretlenir.
- **Async/Await Disiplini:** Tüm G/Ç (I/O) metotları `async Task` / `async Task<T>` döner ve son parametre olarak `CancellationToken cancellationToken = default` alır. `.Result`, `.Wait()`, `.GetAwaiter().GetResult()` ve `async void` kesinlikle yasaktır.
- `Console.WriteLine` kullanılmaz; tüm günlükleme `ILogger<T>` üzerinden yapılandırılmış (structured logging) parametrelerle yapılır (`_logger.LogInformation("Post {PostId} created", postId)`).

## 2. TypeScript / Next.js Standartları
- TypeScript `strict: true` zorunludur; `any` tipi ve gereksiz `@ts-ignore` kullanımı yasaktır (belirsiz tipler için `unknown` ve daraltma/type-guard kullan).
- Bileşenlerde `PascalCase.tsx`, hook'larda `useKebabOrCamel.ts` (`useReelsFeed.ts`), yardımcı ve API modüllerinde tutarlı kebab-case/camelCase yapısı korunur.
- Sunucuda çalışabilen veri getirme ve kabuk bileşenleri varsayılan olarak React Server Component kalır; tarayıcı API'si (`IntersectionObserver`, `video.play()`, state/event) gerektiren bileşenler en küçük yaprak sınırında `"use client"` ile ayrılır.
- Üretim kodunda `console.log` bırakılmaz.

## 3. Mimari ve Temiz Kod Kuralları
- **Controller Sınırı:** API Controller sınıfları iş mantığı, veritabanı sorgusu (`DbContext`) veya haritalama karmaşası içeremez; yalnızca isteği Application katmanına iletir.
- **Kontrol Akışı:** İç içe blok derinliği en fazla 3 seviye olmalıdır; derin `if/else` yerine erken dönüş (**early return**) kullan.
- **Tekrar ve Sabitler:** Tekrarlanan mantık yardımcı metoda/servise alınır; sihirli sayılar ve string değerler (`"ReelsVideo"`, `50 * 1024 * 1024`) anlamlı sabitlere/yapılandırma sınıflarına (`IOptions<T>`) taşınır.
- İlgisiz mevcut yorum ve dokümantasyonlar korunur; yeni eklenen public arayüz ve karmaşık iş kurallarına kısa, amaca yönelik docstring/XML yorum eklenir.
