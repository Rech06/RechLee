# RechLee — Yapay Zeka Prompt Günlüğü

Bu dosya, ödev geliştirme sürecinde Antigravity IDE'de kullanılan kritik promptları, slash command'leri, üretilen çıktıların özetini ve yapılan manuel kontrolleri kayıt altına alır.

---

## Prompt 1 — Çoklu Ajan, Skill ve Rule Mimarisi
- **Kullanılan Slash Command:** `/plan`


/plan RechLee projesi için TikTok ve Instagram benzeri, kısa dikey video (Reels) ve fotoğraf paylaşılabilen, beğeni, yorum ve takip özellikli bir sosyal medya platformu geliştiriyoruz. Teknoloji yığını: Backend C# / .NET 10 Clean Architecture RESTful API (EF Core, ASP.NET Core Identity, JWT, FluentValidation, Swagger, xUnit), Frontend Next.js + Bootstrap 5 (mobile-first responsive).

Önce hiçbir uygulama kodu yazmadan kök dizinde `AGENTS.md`, `.agent/agents/` altında 1 yönetici (`yonetici.md`) + 4 uzman ajan (`mimar.md`, `gelistirici.md`, `tasarimci.md`, `kod-duzenleyici.md` - salt okunur denetçi), `.agent/skills/` altında 5 adet `SKILL.md` (`clean-architecture`, `api-ve-dto`, `identity-guvenlik`, `responsive-reels-ui`, `solid-ve-test`) ve `.agent/rules/` altında 5 adet kural dosyası (`01-kodlama-standartlari.md`, `02-dto-ve-guvenlik.md`, `03-veritabani-ve-migration.md`, `04-hata-yonetimi.md`, `05-ui-ve-responsive.md`) oluştur. Her ajan ve skill dosyasının en üstündeki YAML bloğunda (`---`) en az `name` ve `description` alanları yer alsın.

---

## Prompt 2 — Mimari, İlişki ve Güvenlik İncelemesi
- **Kullanılan Slash Command:** `/grill-me`


/grill-me Oluşturduğun RechLee Clean Architecture yapısını, veritabanı ilişkilerini (AppUser, Post, Like, Comment, Follow) ve API uç noktalarını incele. Eksik veya güvenlik riski olabilecek bir nokta var mı? Varsa bana sor ve netleştirelim.
**
---

## Prompt 3 — Clean Architecture İskeleti, Git ve Test Altyapısı
- **Kullanılan Slash Command:** `/agent`


/agent yonetici Şimdi `src/` altında Clean Architecture katmanlarını (`RechLee.Domain`, `RechLee.Application`, `RechLee.Infrastructure`, `RechLee.API`) ve `tests/RechLee.Tests` xUnit projesini .NET 10 ile oluştur. `git init`, .NET ve Node.js için uygun `.gitignore`, MIT `LICENSE` ve boş `appsettings.example.json` dosyalarını kök dizine ekle. Sonra `dotnet build` ile derlendiğini doğrula.


---


## Prompt 4 — Domain Entity'leri, DbContext, Repository ve SeedData
- **Kullanılan Slash Command:** `/agent`


/agent yonetici Şimdi RechLee'nin çekirdek veri katmanını oluştur:
1. `RechLee.Domain` altında Entity sınıflarını (`UserProfile`, `Post`, `Like`, `Comment` - 1 seviye `ParentCommentId` destekli, `Follow`) ve `MediaType` enum'unu ekle. Soft Delete destekli temel yapı kullan.
2. `RechLee.Infrastructure` altında `AppUser : IdentityUser<Guid>`, `AppDbContext`, PostgreSQL yapılandırması, Generic Repository (`IGenericRepository<T>` ve implementasyonu) ve ilk çalıştırmada 1 Admin, 1 User ve örnek gönderi/yorumları ekleyen `SeedData` mekanizmasını yaz.
3. Sonra `dotnet build` ve `dotnet test` ile doğrula; `kod-duzenleyici` ajanından onay al.


---

## Prompt 5 — Application & API Katmanları (DTO, JWT, Identity, Swagger, Testler)
- **Kullanılan Slash Command:** `/agent`


/agent yonetici Şimdi `RechLee.Application` ve `RechLee.API` katmanlarını tamamla:
1. Tüm entity'ler için `record` DTO'lar, servis arayüzleri/implementasyonları ve FluentValidation doğrulamalarını yaz (entity'leri doğrudan API'den döndürme).
2. ASP.NET Core Identity + JWT (Access & Refresh Token JSON yanıtlı) ile kayıt ol, giriş yap, çıkış yap, token yenileme ve `Admin` / `User` rol bazlı yetkilendirme uç noktalarını ekle.
3. Gönderi (Keşfet/Takip edilenler, arama, oluşturma, soft delete, HTTP Range 206 destekli medya sunumu), beğeni, 1 seviye yanıtlı yorum (gönderi sahibi yorum silebilmeli), takip/takipçi listeleri ve avatar yükleme uç noktalarını oluştur.
4. Global Exception Handling middleware, CORS ve Swagger/OpenAPI belgelemesini ekle.
5. `dotnet build` ve `dotnet test` ile doğrula; `kod-duzenleyici` ajanından onay al.

---

## Prompt 6 — Next.js Frontend, BFF Auth Proxy ve Responsive Reels Arayüzü
- **Kullanılan Slash Command:** `/agent`



/agent yonetici Şimdi `src/RechLee.Web` altında Next.js (App Router, TypeScript) ve Bootstrap 5 kullanarak RechLee'nin responsive web ve mobil arayüzünü oluştur:
1. Mimari ve Güvenlik: Doğrudan veritabanına erişme; yalnızca `RechLee.API` ile iletişim kur. `/grill-me` kararımıza uygun olarak Next.js Route Handlers üzerinden BFF Proxy kur ve JWT Access/Refresh token'ları `HttpOnly`, `SameSite=Lax` cookie içinde güvenle sakla. `.env.example` dosyasını ekle.
2. Tasarım (TikTok/Instagram tarzı): Karanlık tema destekli, mobile-first tasarım yap. Mobilde sabit alt navigasyon çubuğu, masaüstünde sol yan menü kullan.
3. Sayfalar ve Özellikler:
   - Giriş Yap / Kayıt Ol sayfaları
   - Ana Akış (Keşfet / Takip Edilenler sekmeleri, `scroll-snap-type: y mandatory` ile dikey Reels/fotoğraf akışı, beğeni butonu, 1 seviye yanıtlı yorum çekmecesi/modalı)
   - Gönderi Oluşturma (görsel veya video + istemci tarafında ilk kare thumbnail çıkarıp birlikte yükleme)
   - Profil Sayfası (avatar, biyografi, takip/takipten çık, takipçi/takip edilen listeleri ve 3'lü medya ızgarası)
   - Arama Sayfası (kullanıcı ve gönderi arama)
4. Tüm ekranlarda 375px mobil ve 1440px masaüstü genişliğinde yatay taşma olmamasına dikkat et. Son olarak `npm run build` ile derlendiğini doğrula ve `kod-duzenleyici` ajanından onay al.

---

## Prompt 7 — README.md, ER Diyagramı, Postman Koleksiyonu ve Depo Hijyeni
- **Kullanılan Slash Command:** `/agent`


/agent yonetici Ödev yönergesindeki GitHub ve dokümantasyon standartlarını tamamla:
1. `docs/` klasörüne Mermaid formatında bir ER diyagramı (`docs/er-diagram.md`) ve temel API uç noktalarını içeren bir Postman koleksiyonu (`docs/api-collection.json`) ekle.
2. Kök dizinde kapsamlı bir `README.md` oluştur. En üst bölümde tıklanabilir Canlı Demo ve Canlı API / Swagger linkleri için açık yer tutucular bulunsun. İçerikte: proje özeti, temel özellikler, mimari açıklama (ER diyagramı bağlantılı), kullanılan teknolojiler ve AI araçları, yerel kurulum adımları, masaüstü ve mobil ekran görüntüleri bölümü (`assets/`), 60-90 saniyelik demo video bağlantısı yer tutucusu ve 2-3 cümlelik Yapay Zeka Kullanım Beyanı yer alsın.
3. Son olarak depo hijyenini kontrol et (`bin/`, `obj/`, `node_modules/`, `.env` gibi dosyalar `.gitignore` içinde mi?).


---

## Prompt 8 — Anlık Fotoğraf Çekme, Müzik Ekleme ve Doğrudan Mesajlaşma (DM)
**Kullanılan slash command:** `/agent`


/agent yonetici Mevcut RechLee projesine (.NET 10 Web API, EF Core PostgreSQL, Next.js frontend) iki yeni özellik ekle:

1. Anlık Fotoğraf Çekme ve Müzik Ekleyerek Paylaşma:
   - Frontend (Oluştur sayfası): `navigator.mediaDevices.getUserMedia` kullanarak doğrudan tarayıcıdan/mobilden anlık fotoğraf çekme (kamera önizleme, çek, yeniden çek) seçeneği ekle.
   - Müzik ekleme: Gönderiye isteğe bağlı bir ses dosyası (mp3/wav/m4a) yükleme veya hazır/harici bir müzik önizleme URL'si ekleme alanı koy; akışta (Reels/fotoğraf kartında) fotoğraf görüntülenirken müziği oynat/durdur (mute/unmute) kontrolü göster.
   - Backend: `Post` entity'sine `AudioUrl` (nullable) gibi gerekli alanları ekle, medya yükleme servisinde ses dosyası boyut/tip doğrulamasını yap.

2. Kullanıcılar Arası Mesajlaşma (DM):
   - Domain/Infrastructure: `Conversation` ve `Message` entity'lerini oluştur (gönderici, alıcı, mesaj içeriği, okundu bilgisi, oluşturulma tarihi). Gerekli EF Core yapılandırmalarını ve yeni bir migration ekle.
   - Backend API: Sohbet listesini getirme, belirli bir kullanıcıyla mesaj geçmişini getirme (sayfalama/cursor), yeni mesaj gönderme ve okundu olarak işaretleme endpoint'lerini (`MessagesController`) ekle. Tüm endpoint'lerde JWT doğrulaması ve yalnızca sohbet katılımcılarının erişebilmesi kontrolü olsun.
   - Frontend: Sol menüye "Mesajlar" sekmesi ekle; sohbet listesi ve mesajlaşma ekranı oluştur (mobilde 375px taşma olmasın). Gerçek zamanlıya yakın deneyim için basit periyodik yenileme (polling) veya varsa SignalR kullan. Profil sayfasına da "Mesaj Gönder" butonu ekle.

3. Doğrulama:
   - Backend için `dotnet build` ve frontend için `npm run build` ile hatasız derlendiğini doğrula.
   - Yeni migration dosyasını oluşturduktan sonra bana Neon veritabanına uygulamak için çalıştırmam gereken `dotnet ef database update` komutunu bildir.
   - `kod-duzenleyici` ajanından onay al.

---

## Prompt 9 — Anlık Bildirim Sistemi ve Sesli/Görüntülü Arama (WebRTC + SignalR)
**Kullanılan slash command:** `/agent`


/agent yonetici Mevcut RechLee projesine (.NET 10 Web API, EF Core PostgreSQL, Next.js frontend) mesajlar kısmında sesli/görüntülü arama ve anlık bildirim özelliklerini ekle:

1. Bildirim Sistemi (Yeni Mesaj & Gelen Arama):
   - Frontend: Kullanıcı yeni bir mesaj veya gelen arama aldığında ekranın köşesinde şık bir bildirim (toast) göster ve kısa bir bildirim/zil sesi çal.
   - İzin verilmişse tarayıcı `Notification` API ile sekme arka plandayken de masaüstü bildirimi gönder.
   - Sol menüdeki "Mesajlar" sekmesinin yanında okunmamış mesaj/çağrı sayısını gösteren kırmızı rozet (badge) ekle.
   - Gelen arama için ekranda "Cevapla" / "Reddet" butonları olan bir modal aç.

2. Mesajlar Kısmında Sesli/Görüntülü Arama (WebRTC + SignalR):
   - Backend: `RechLee.API` içine SignalR `CallHub` (veya mesajlaşma + arama için ortak `ChatHub`) ekle; JWT doğrulamasıyla çalışsın. Kullanıcıların birbirine `StartCall`, `AcceptCall`, `RejectCall`, `EndCall`, `SendOffer`, `SendAnswer`, `SendIceCandidate` sinyallerini iletsin.
   - Frontend: Mesajlaşma ekranının üst çubuğuna "Sesli Ara" ve "Görüntülü Ara" butonları ekle. WebRTC (`RTCPeerConnection` + ücretsiz Google STUN sunucusu `stun:stun.l.google.com:19302`) kullanarak iki tarayıcı/cihaz arasında sesli ve görüntülü görüşmeyi kur. Mikrofon kapatma (mute), kamera kapatma ve aramayı sonlandırma kontrolleri koy.

3. Doğrulama:
   - Backend (`dotnet build`) ve frontend (`npm run build`) derlemelerini hatasız tamamla.
   - Render ve Vercel'de SignalR/WebSocket bağlantısının sorunsuz çalışması için gerekli CORS/SignalR ayarlarını kontrol et.
   - `kod-duzenleyici` ajanından onay al.
   - Bu yeni prompt'u da `PROMPTS.md` dosyasına ekle.




----



## Prompt 10 — Kalıcı Medya Depolama (Cloudinary) ve Otomatik SeedData Çalıştırma
**Kullanılan slash command:** `/agent`

/agent yonetici RechLee projesini canlı ortam (Render) için kalıcı ve eksiksiz hale getirmek amacıyla şu iki görevi uygula:

1. Kalıcı Medya Depolama (Cloudinary):
  - Backend: `RechLee.Infrastructure` projesine `CloudinaryDotNet` NuGet paketini ekle.
  - `CloudinaryOptions` (`CloudName`, `ApiKey`, `ApiSecret`) sınıfını oluştur ve `appsettings` / `Environment` üzerinden (`Cloudinary` section) bağla.
  - Mevcut `IMediaStorageService` arayüzünü uygulayan `CloudinaryMediaStorageService` sınıfını yaz; mevcut magic-byte doğrulama ve boyut sınırlarını (`Photo <= 10 MB`, `ReelsVideo <= 50 MB`, `Thumbnail <= 2 MB`, `Avatar <= 5 MB`) koru.
  - `Cloudinary:CloudName` tanımlıysa DI'da `CloudinaryMediaStorageService`'i, tanımlı değilse yerel geliştirme ve testlerin bozulmaması için mevcut `MagicByteMediaStorageService`'i kullan.

2. Otomatik SeedData Çalıştırma (`Program.cs`):
  - `RechLee.API/Program.cs` içinde `app.Build();` sonrasında bir scope açarak `SeedData.SeedAsync()` metodunu idempotent olarak çağır (şifreler tanımlı değilse mevcut davranıştaki gibi uyarı loglayıp atlasın).

3. Doğrulama:
  - Backend (`dotnet build RechLee.slnx` ve `dotnet test RechLee.slnx`) ile tüm testlerin geçtiğini doğrula.
  - `kod-duzenleyici` ajanından onay al.
  - Bu yeni prompt'u da `PROMPTS.md` dosyasına ekle.

----