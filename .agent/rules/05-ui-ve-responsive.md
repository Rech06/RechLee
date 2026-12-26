---
trigger: always_on
description: RechLee Next.js + Bootstrap 5 mobile-first responsive tasarım, dikey Reels oynatıcı ve erişilebilirlik kuralları.
---

# 05 — UI ve Responsive Tasarım Kuralları

## 1. Mobile-First ve Bootstrap 5 Disiplini
- Tüm sayfalar ve bileşenler önce mobil (`360px–430px`) görünüm için tasarlanır; `md` (`768px`) ve `lg` (`992px`) kırılımlarıyla tablet ve masaüstüne uyarlanır.
- Yerleşim için Bootstrap 5 grid (`container`, `row`, `col-*`), spacing/flex utility sınıfları ve merkezi SCSS/CSS değişkenleri kullanılır. Tekrarlı veya karmaşık inline `style={{...}}` kullanımı yasaktır.
- Hiçbir ekran boyutunda (`360px`, `768px`, `1280px+`) yatay kaydırma taşması (`overflow-x`) oluşamaz.

## 2. Dikey Reels ve Medya Kuralları
- Dikey Reels akışı `height: 100dvh` ve CSS `scroll-snap-type: y mandatory` kullanır (`100vh` mobil tarayıcı adres çubuğu zıplamasına yol açtığı için tercih edilmez).
- Masaüstü ekranlarda dikey Reels oynatıcı maksimum `430px` genişlik ve `9 / 16` en-boy oranıyla ortalanır; tüm geniş ekrana çirkin şekilde yayılmaz.
- Aynı anda **yalnızca görünür** tek video oynatılır (`IntersectionObserver`, `threshold >= 0.75`); kaydırma ile ekrandan çıkan video hemen duraklatılır.
- Fotoğraflar `object-fit: cover` ile düzgün kırpılır; `<img>` / `next/image` öğelerinde anlamlı `alt` açıklaması zorunludur.

## 3. Etkileşim, Yükleme ve Durum Kapsamı
- Her veri bağımlı görünüm (Keşfet, Takip Edilenler akışı, Arama, Takipçi/Takip listeleri, Profil ızgarası) dört durumu eksiksiz sunar: **Yükleniyor** (Skeleton), **Boş** (yönlendirici çağrı), **Hata** (anlaşılır Türkçe mesaj + Yeniden Dene), **Başarılı**.
- Beğeni ve takip aksiyonları optimistic UI ile anlık tepki verir; API hatasında önceki duruma geri döner.
- Video yükleme akışında istemci tarafında `<canvas>` ile ilk kare thumbnail çıkarılıp önizlenir ve ayrı alan olarak gönderilir; 1 seviye yanıtlı yorumlarda gönderi/yorum sahibi silme aksiyonları sunulur.
- Tüm etkileşimli ikon butonlar minimum `44x44px` dokunma alanına ve ekran okuyucular için `aria-label` niteliğine sahip olmalıdır.
- **XSS Koruması:** `dangerouslySetInnerHTML`, doğrulanmamış dinamik `javascript:` URL'leri ve tarayıcıda ham JWT saklanması kesinlikle yasaktır.
