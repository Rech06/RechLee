---
name: responsive-reels-ui
description: >-
  Next.js App Router ve Bootstrap 5 kullanarak TikTok ve Instagram benzeri mobile-first
  dikey scroll-snap Reels akışı, 9:16 video oynatıcı, fotoğraf/profil ızgarası ve
  etkileşim bileşenlerini geliştirmek için bu beceriyi kullanın.
---

# Mobile-First Responsive Reels ve Sosyal Medya UI (Next.js + Bootstrap 5)

Bu beceri, **RechLee** arayüzünün mobil öncelikli, akıcı, 60fps hissi veren ve masaüstünde dengeli çalışan şekilde geliştirilmesi için pratik adımları içerir.

## 1. Responsive Kabuk (App Shell) Mimarisi

- **Mobil (`< 768px`, varsayılan):**
  - Tam ekran dikey içerik alanı.
  - Alt kısımda sabit gezinme çubuğu (`bottom-nav`): Akış (Reels), Keşfet, Paylaş (`+`), Bildirim/Takip, Profil.
  - Dokunma hedefleri en az `44x44px`; alt güvenli alan (`env(safe-area-inset-bottom)`) desteği.
- **Tablet & Masaüstü (`>= 768px` / `md` ve `lg` Bootstrap kırılımları):**
  - Sol tarafta sabit dar/geniş gezinme rayı (`d-none d-md-flex`).
  - Ortada dikey Reels sahnesi (`max-width: 430px`, `aspect-ratio: 9 / 16`, `max-height: calc(100dvh - 2rem)`), sağında etkileşim butonları.
  - Alt gezinme çubuğu masaüstünde gizlenir (`d-md-none`).

## 2. Dikey Reels Feed ve Keşfet/Takip Akışı Mekaniği

1. **Akış Sekmeleri:** Üst alanda **Keşfet** (`feed=explore`) ve **Takip Edilenler** (`feed=following` — oturum gerektirir) geçişi sunulur.
2. **CSS Scroll Snap:**
   - Kapsayıcı: `height: 100dvh; overflow-y: scroll; scroll-snap-type: y mandatory; overscroll-behavior-y: contain;`
   - Her Reels kartı: `height: 100dvh; scroll-snap-align: start; scroll-snap-stop: always;`
3. **Video Oynatma Yaşam Döngüsü (`IntersectionObserver`):**
   - `threshold: 0.75` ile görünür alana giren tek videoyu `video.play()` yap, ekrandan çıkan videoları `video.pause()` yap.
   - Tarayıcı autoplay politikası nedeniyle videolar ilk açılışta `muted` ve `playsInline` + `loop` başlar; global bir `isMuted` state'i ile kullanıcı sesi açtığında sonraki videolarda da tercih korunur.
   - Videoya tek dokunuş/tıklama oynat/duraklat veya ses aç/kapa tepkisi verir ve kısa süreli görsel durum ikonu gösterir.
   - Video akışı `/api/v1/media/...` üzerinden HTTP `206 Range` destekli akıtılır; yalnızca aktif video ile komşular (`activeIndex ± 1`) tam `<video>` yükler, uzaktakiler backend'den gelen `ThumbnailUrl` posterini gösterir.
4. **Sağ Etkileşim Rayı & Alt Bilgi Katmanı:**
   - Alt sol: `@kullaniciadi` (link), takip rozeti, 2 satır kırpılmış açıklama (`line-clamp`), okunabilirlik için alt gradyan (`linear-gradient` overlay).
   - Sağ dikey ray: Yazar avatarı + hızlı takip (`+`), Beğeni ikonu + sayaç, Yorum ikonu + sayaç, Paylaş butonu, Ses ikonu.

## 3. Instagram Tarzı Profil, Arama ve Keşfet Izgarası

- Keşfet, Arama (`/users/search`, `/posts?q=`) ve Profil sayfalarında Bootstrap 5 `row g-1` veya CSS Grid (`grid-template-columns: repeat(3, 1fr)`) kullan.
- Gönderi kartları fotoğrafta `aspect-ratio: 1 / 1` (veya `4 / 5`), Reels sekmesinde `aspect-ratio: 9 / 16` ile hizalanır; `object-fit: cover` uygulanır ve video kartlarında `ThumbnailUrl` gösterilir.
- Profil başlığında **Takipçiler** ve **Takip Edilenler** sayılarına tıklandığında sayfalı liste modalı açılır.
- Profil düzenleme alanında avatar yükleme (`PUT /users/me/avatar`) önizlemeli sunulur.

## 4. Etkileşimler, BFF Oturumu ve Form Akışları

- **BFF Oturumu:** Giriş/kayıt/çıkış ve korumalı API çağrıları Next.js BFF Route Handler (`/api/auth/*`, `/api/proxy/*`) üzerinden yürür; tarayıcı tarafında ham JWT saklanmaz.
- **Optimistic UI:** Beğeni ve Takip butonlarında tıklama anında UI sayacını ve ikon durumunu güncelle; API çağrısı başarısız olursa önceki duruma geri dön (rollback) ve toast hata bildirimi göster.
- **Yorum Çekmecesi (1 Seviye Yanıt + Moderasyon):** Mobilde alt sayfadan yükselen çekmece / Bootstrap Offcanvas (`offcanvas-bottom`), masaüstünde yan çekmece veya modal. Root yorumların altında "Yanıtla" ve "Yanıtları Gör" (1 seviye `ParentCommentId`); yorum sahibi veya gönderi sahibi için silme butonu sunulur.
- **İçerik Yükleme & İstemci Thumbnail:** Video seçildiğinde tarayıcıda gizli `<video>` + `<canvas>` ile ilk kare (`image/webp` veya `image/jpeg`) thumbnail otomatik çıkarılır, kullanıcıya önizlenir ve `POST /api/v1/posts` isteğinde `file` + `thumbnail` olarak gönderilir.
- **Durum Yönetimi:** Her görünümde `Skeleton` yükleme, boş durum mesajı, hata durumunda "Tekrar Dene" aksiyonu bulundur.

## 5. Doğrulama Adımları

1. `375x812` (mobil), `768x1024` (tablet) ve `1440x900` (masaüstü) genişliklerinde yatay taşma (`scrollWidth > innerWidth`) olmadığını doğrula.
2. Dikey kaydırmada aynı anda iki videonun birden sesli/oynar durumda kalmadığını kontrol et.
3. TypeScript derleme (`tsc --noEmit`) ve Next.js build kontrollerini hatasız tamamla.
