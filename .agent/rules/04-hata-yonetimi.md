---
trigger: always_on
description: RechLee Backend merkezi ProblemDetails hata yönetimi ve Frontend tutarlı hata gösterimi kuralları.
---

# 04 — Hata Yönetimi Kuralları

## 1. Tek Tip API Hata Sözleşmesi (`ProblemDetails`)
- Tüm başarısız API yanıtları RFC 9457 / RFC 7807 standardına uygun `ProblemDetails` (doğrulama hatalarında `ValidationProblemDetails`) formatında döner.
- Her hata yanıtında şu alanlar tutarlı bulunur: `type`, `title`, `status`, `detail`, `instance` ve `extensions` altında `traceId` ile makine-okunabilir `errorCode` (ör. `POST_NOT_FOUND`, `UNAUTHORIZED_ACTION`, `INVALID_MEDIA_SIGNATURE`).

## 2. Merkezi İstisna Yakalama (`IExceptionHandler`)
- Controller ve Application servisleri hata yakalayıp manuel HTTP cevabı döndürmek için `try-catch` bloklarıyla kirletilmez.
- Tüm istisnalar `RechLee.API` içindeki merkezi `GlobalExceptionHandler` (`IExceptionHandler`) tarafından yakalanıp doğru HTTP durum koduna eşlenir:
  - `ValidationException` -> `400 Bad Request` (`ValidationProblemDetails`)
  - `UnauthorizedAccessException` -> `401 Unauthorized`
  - `ForbiddenException` -> `403 Forbidden`
  - `NotFoundException` -> `404 Not Found`
  - `ConflictException` -> `409 Conflict`
  - `PayloadTooLargeException` -> `413 Payload Too Large`
  - `BusinessRuleException` -> `422 Unprocessable Entity`
  - Beklenmeyen diğer hatalar -> `500 Internal Server Error`

## 3. İstisna Hijyeni ve Gizlilik
- **Boş `catch` bloğu yasaktır.** Geçerli bir kurtarma senaryosunda yakalanan hata mutlaka `ILogger` ile loglanır.
- Production ortamında stack trace, SQL mesajı, dosya yolu veya iç istisna ayrıntısı istemciye asla gönderilmez; kullanıcıya genel ve güvenli bir açıklama, geliştiriciye ise sunucu loglarında `traceId` eşleşmesi sunulur.

## 4. Frontend & BFF Hata Yönetimi
- Next.js BFF Route Handler'ları ve istemci API sarmalayıcısı tüm `4xx`/`5xx` yanıtlarını `ProblemDetails` tipine parse eder; hataları sessizce yutmak yasaktır.
- `401` durumunda Next.js BFF katmanı `HttpOnly` cookie'deki Refresh Token ile `/api/v1/auth/refresh` yenilemesini bir kez dener; yenileme de başarısızsa oturum cookie'leri temizlenir ve kullanıcı giriş ekranına yönlendirilir.
- Form hatalarında (`errors` sözlüğü) ilgili alanın altında mesaj gösterilir; genel işlemlerde (optimistic beğeni/takip geri alımı vb.) kullanıcı dostu Türkçe bildirim sunulur.
