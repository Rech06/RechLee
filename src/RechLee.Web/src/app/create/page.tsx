"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import {
  useCallback,
  useEffect,
  useRef,
  useState,
  type ChangeEvent,
  type DragEvent,
  type FormEvent,
} from "react";
import { AppShell } from "@/components/layout/AppShell";
import { useAuth } from "@/components/providers/AuthProvider";
import { useToast } from "@/components/providers/ToastProvider";
import { ApiError, getErrorMessage, getFieldError, postsApi } from "@/lib/api/client";
import { formatDuration } from "@/lib/utils/format";
import {
  classifySelectedPostFile,
  extractVideoMetadataAndThumbnail,
  MAX_REELS_DURATION_SECONDS,
} from "@/lib/utils/media";

export const dynamic = "force-dynamic";

const MAX_CAPTION_LENGTH = 2200;

export default function CreatePostPage() {
  const router = useRouter();
  const { user, isLoading: isAuthLoading } = useAuth();
  const { showToast } = useToast();

  const fileInputRef = useRef<HTMLInputElement | null>(null);
  const selectionSequenceRef = useRef(0);

  const [selectedFile, setSelectedFile] = useState<File | null>(null);
  const [fileKind, setFileKind] = useState<"video" | "photo" | null>(null);
  const [previewUrl, setPreviewUrl] = useState<string | null>(null);

  const [thumbnailBlob, setThumbnailBlob] = useState<Blob | null>(null);
  const [thumbnailPreviewUrl, setThumbnailPreviewUrl] = useState<string | null>(null);
  const [durationSeconds, setDurationSeconds] = useState<number | null>(null);
  const [isExtractingThumbnail, setIsExtractingThumbnail] = useState(false);

  const [caption, setCaption] = useState("");
  const [isDragging, setIsDragging] = useState(false);
  const [isUploading, setIsUploading] = useState(false);

  const [fileError, setFileError] = useState<string | null>(null);
  const [durationWarning, setDurationWarning] = useState<string | null>(null);
  const [submitError, setSubmitError] = useState<string | null>(null);
  const [fieldErrors, setFieldErrors] = useState<Record<string, string[]>>({});

  const revokeMediaUrls = useCallback(
    (mediaUrl: string | null, thumbUrl: string | null) => {
      if (mediaUrl) {
        URL.revokeObjectURL(mediaUrl);
      }
      if (thumbUrl) {
        URL.revokeObjectURL(thumbUrl);
      }
    },
    [],
  );

  useEffect(() => {
    return () => {
      revokeMediaUrls(previewUrl, thumbnailPreviewUrl);
    };
  }, [previewUrl, revokeMediaUrls, thumbnailPreviewUrl]);

  const resetSelection = () => {
    selectionSequenceRef.current += 1;
    revokeMediaUrls(previewUrl, thumbnailPreviewUrl);
    setSelectedFile(null);
    setFileKind(null);
    setPreviewUrl(null);
    setThumbnailBlob(null);
    setThumbnailPreviewUrl(null);
    setDurationSeconds(null);
    setIsExtractingThumbnail(false);
    setDurationWarning(null);
    setFileError(null);
    setSubmitError(null);
    setFieldErrors({});
    if (fileInputRef.current) {
      fileInputRef.current.value = "";
    }
  };

  const handleFileSelected = async (file: File) => {
    setFileError(null);
    setDurationWarning(null);
    setSubmitError(null);
    setFieldErrors({});

    const classification = classifySelectedPostFile(file);
    if (classification.kind === "invalid") {
      resetSelection();
      setFileError(classification.error ?? "Geçersiz dosya seçildi.");
      return;
    }

    const currentSequence = ++selectionSequenceRef.current;
    revokeMediaUrls(previewUrl, thumbnailPreviewUrl);
    const objectUrl = URL.createObjectURL(file);

    setSelectedFile(file);
    setFileKind(classification.kind);
    setPreviewUrl(objectUrl);
    setThumbnailBlob(null);
    setThumbnailPreviewUrl(null);
    setDurationSeconds(null);
    setIsExtractingThumbnail(false);

    if (classification.kind === "video") {
      setIsExtractingThumbnail(true);
      try {
        const extracted = await extractVideoMetadataAndThumbnail(file);
        if (selectionSequenceRef.current !== currentSequence) {
          URL.revokeObjectURL(extracted.thumbnailPreviewUrl);
          return;
        }

        setThumbnailBlob(extracted.thumbnailBlob);
        setThumbnailPreviewUrl(extracted.thumbnailPreviewUrl);
        setDurationSeconds(extracted.durationSeconds);

        if (
          extracted.rawDurationSeconds > MAX_REELS_DURATION_SECONDS ||
          extracted.durationSeconds > MAX_REELS_DURATION_SECONDS
        ) {
          setDurationWarning(
            `Reels video süresi en fazla ${MAX_REELS_DURATION_SECONDS} saniye (3 dk) olabilir. Seçilen video: ${extracted.durationSeconds} saniye.`,
          );
        }
      } catch (err: unknown) {
        if (selectionSequenceRef.current !== currentSequence) {
          return;
        }
        setFileError(
          getErrorMessage(
            err,
            "Videodan ilk kare thumbnail çıkarılamadı. Lütfen farklı bir video deneyiniz.",
          ),
        );
      } finally {
        if (selectionSequenceRef.current === currentSequence) {
          setIsExtractingThumbnail(false);
        }
      }
    }
  };

  const handleInputChange = (event: ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0];
    if (file) {
      void handleFileSelected(file);
    }
  };

  const handleDrop = (event: DragEvent<HTMLDivElement>) => {
    event.preventDefault();
    setIsDragging(false);
    const file = event.dataTransfer.files?.[0];
    if (file) {
      void handleFileSelected(file);
    }
  };

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setSubmitError(null);
    setFieldErrors({});

    if (!selectedFile || !fileKind) {
      setFileError("Lütfen paylaşmak için bir fotoğraf veya Reels videosu seçiniz.");
      return;
    }

    if (fileKind === "video") {
      if (!thumbnailBlob) {
        setFileError("Video için ilk kare thumbnail henüz hazır değil.");
        return;
      }
      if (!durationSeconds || durationSeconds <= 0 || durationSeconds > MAX_REELS_DURATION_SECONDS) {
        setDurationWarning(
          `Reels video süresi 1 ile ${MAX_REELS_DURATION_SECONDS} saniye arasında olmalıdır.`,
        );
        return;
      }
    }

    const formData = new FormData();
    formData.append("file", selectedFile);

    const trimmedCaption = caption.trim();
    if (trimmedCaption.length > 0) {
      formData.append("caption", trimmedCaption);
    }

    // Fotoğraf gönderilerinde durationSeconds ve thumbnail kesinlikle gönderilmez
    if (fileKind === "video" && thumbnailBlob && durationSeconds) {
      formData.append("thumbnail", thumbnailBlob, "thumbnail.jpg");
      formData.append("durationSeconds", String(durationSeconds));
    }

    setIsUploading(true);
    try {
      await postsApi.create(formData);
      showToast("Gönderin başarıyla paylaşıldı!", "success");
      router.push("/");
    } catch (err: unknown) {
      if (err instanceof ApiError) {
        if (err.problem.errors) {
          setFieldErrors(err.problem.errors);
        }
        setSubmitError(err.problem.detail ?? err.problem.title ?? err.message);
      } else {
        setSubmitError(getErrorMessage(err, "Gönderi paylaşılırken hata oluştu."));
      }
    } finally {
      setIsUploading(false);
    }
  };

  const captionError = getFieldError(fieldErrors, "caption");
  const serverFileError =
    getFieldError(fieldErrors, "file") ??
    getFieldError(fieldErrors, "thumbnail") ??
    getFieldError(fieldErrors, "durationSeconds");

  const canSubmit =
    Boolean(selectedFile) &&
    Boolean(fileKind) &&
    !isExtractingThumbnail &&
    !isUploading &&
    !fileError &&
    !durationWarning &&
    (fileKind === "photo" || (Boolean(thumbnailBlob) && Boolean(durationSeconds)));

  return (
    <AppShell>
      <div className="container py-4">
        <div className="row justify-content-center">
          <div className="col-12 col-lg-9 col-xl-8">
            <header className="mb-4">
              <h1 className="h3 fw-bold mb-1">Yeni İçerik Paylaş</h1>
              <p className="text-secondary small mb-0">
                Dikey Reels videosu (.mp4, .webm — maks 50 MB / 180 sn) veya fotoğraf
                (.jpg, .png, .webp — maks 10 MB) yükleyebilirsin.
              </p>
            </header>

            {isAuthLoading ? (
              <div className="rl-card p-4">
                <div className="rl-skeleton rl-skeleton-user-pill w-100 mb-3" />
                <div className="rl-skeleton rl-skeleton-user-pill w-75" />
              </div>
            ) : !user ? (
              <div className="rl-card p-4 p-md-5 text-center">
                <i
                  className="bi bi-lock-fill fs-1 text-info d-block mb-3"
                  aria-hidden="true"
                />
                <h2 className="h5 fw-bold mb-2">Paylaşım İçin Oturum Aç</h2>
                <p className="text-secondary small mb-4">
                  Reels videosu veya fotoğraf paylaşmak için RechLee hesabına giriş
                  yapmalısın.
                </p>
                <div className="d-flex justify-content-center gap-2">
                  <Link
                    href="/login?next=/create"
                    className="btn rl-btn-accent px-4 d-inline-flex align-items-center"
                  >
                    Giriş Yap
                  </Link>
                  <Link
                    href="/register"
                    className="btn btn-outline-light rl-btn-touch px-4 d-inline-flex align-items-center"
                  >
                    Kayıt Ol
                  </Link>
                </div>
              </div>
            ) : (
              <form
                onSubmit={(e) => void handleSubmit(e)}
                className="rl-card p-3 p-md-4"
                noValidate
              >
                {submitError ? (
                  <div className="alert alert-danger small py-2 mb-3" role="alert">
                    {submitError}
                  </div>
                ) : null}

                {fileError || serverFileError ? (
                  <div className="alert alert-danger small py-2 mb-3" role="alert">
                    {fileError ?? serverFileError}
                  </div>
                ) : null}

                {durationWarning ? (
                  <div className="alert alert-warning small py-2 mb-3" role="alert">
                    <i className="bi bi-clock-history me-2" aria-hidden="true" />
                    {durationWarning}
                  </div>
                ) : null}

                <div className="row g-4 align-items-start">
                  {/* Sol Kolon: Dosya Seçimi veya Önizleme */}
                  <div className="col-12 col-md-6 d-flex flex-column align-items-center">
                    <input
                      ref={fileInputRef}
                      id="postMediaFile"
                      type="file"
                      accept=".mp4,.webm,.jpg,.jpeg,.png,.webp,video/mp4,video/webm,image/jpeg,image/png,image/webp"
                      className="d-none"
                      onChange={handleInputChange}
                      disabled={isUploading}
                    />

                    {!selectedFile || !previewUrl ? (
                      <div
                        className={`rl-dropzone w-100 p-4 p-md-5 text-center ${
                          isDragging ? "rl-dropzone-active" : ""
                        }`}
                        onDragOver={(e) => {
                          e.preventDefault();
                          setIsDragging(true);
                        }}
                        onDragLeave={() => setIsDragging(false)}
                        onDrop={handleDrop}
                      >
                        <i
                          className="bi bi-cloud-arrow-up fs-1 text-info d-block mb-3"
                          aria-hidden="true"
                        />
                        <h2 className="h6 fw-bold mb-1">
                          Video veya Fotoğrafını Buraya Bırak
                        </h2>
                        <p className="text-secondary small mb-3">
                          MP4, WebM, JPG, PNG veya WebP seçebilirsin (.svg engellenir).
                        </p>
                        <button
                          type="button"
                          className="btn rl-btn-accent px-4"
                          onClick={() => fileInputRef.current?.click()}
                        >
                          Dosya Seç
                        </button>
                      </div>
                    ) : (
                      <div className="w-100 d-flex flex-column align-items-center gap-3">
                        <div className="rl-preview-frame-916 position-relative">
                          {fileKind === "video" ? (
                            <video
                              src={previewUrl}
                              controls
                              playsInline
                              muted
                              className="rl-media-cover"
                            />
                          ) : (
                            <img
                              src={previewUrl}
                              alt="Seçilen fotoğraf önizlemesi"
                              className="rl-media-cover"
                            />
                          )}
                        </div>

                        <div className="d-flex align-items-center justify-content-between w-100 gap-2">
                          <span className="small text-secondary text-truncate">
                            {selectedFile.name}
                          </span>
                          <button
                            type="button"
                            className="btn btn-outline-secondary btn-sm rl-btn-touch flex-shrink-0"
                            onClick={resetSelection}
                            disabled={isUploading}
                          >
                            Değiştir
                          </button>
                        </div>
                      </div>
                    )}
                  </div>

                  {/* Sağ Kolon: Video Thumbnail Bilgisi + Açıklama + Gönder */}
                  <div className="col-12 col-md-6 d-flex flex-column gap-3">
                    {fileKind === "video" ? (
                      <div className="rl-surface-elevated rounded-3 p-3">
                        <div className="d-flex align-items-center justify-content-between mb-2">
                          <span className="small fw-semibold">
                            Otomatik İlk Kare Thumbnail
                          </span>
                          {durationSeconds ? (
                            <span className="badge text-bg-dark border border-secondary-subtle">
                              Süre: {formatDuration(durationSeconds)} ({durationSeconds} sn)
                            </span>
                          ) : null}
                        </div>

                        {isExtractingThumbnail ? (
                          <div className="d-flex align-items-center gap-2 small text-info py-2">
                            <span
                              className="spinner-border spinner-border-sm"
                              aria-hidden="true"
                            />
                            <span>İlk kare çıkarılıyor...</span>
                          </div>
                        ) : thumbnailPreviewUrl ? (
                          <div className="d-flex align-items-center gap-3">
                            <div className="rl-thumb-preview flex-shrink-0">
                              <img
                                src={thumbnailPreviewUrl}
                                alt="Otomatik çıkarılan video kapak görseli"
                                className="rl-media-cover"
                              />
                            </div>
                            <p className="small text-secondary mb-0">
                              Video kapağı ilk kareden otomatik oluşturuldu ve gönderiyle
                              birlikte yüklenecek.
                            </p>
                          </div>
                        ) : (
                          <p className="small text-warning mb-0">
                            Thumbnail hazırlanamadı.
                          </p>
                        )}
                      </div>
                    ) : null}

                    <div>
                      <div className="d-flex justify-content-between align-items-center mb-1">
                        <label
                          htmlFor="postCaption"
                          className="form-label small fw-semibold mb-0"
                        >
                          Açıklama
                        </label>
                        <span className="small text-secondary">
                          {caption.length} / {MAX_CAPTION_LENGTH}
                        </span>
                      </div>
                      <textarea
                        id="postCaption"
                        rows={5}
                        maxLength={MAX_CAPTION_LENGTH}
                        className={`form-control rl-input ${captionError ? "is-invalid" : ""}`}
                        placeholder="Gönderin hakkında bir şeyler yaz, etiket ekle..."
                        value={caption}
                        onChange={(e) => setCaption(e.target.value)}
                        disabled={isUploading}
                      />
                      {captionError ? (
                        <div className="invalid-feedback">{captionError}</div>
                      ) : null}
                    </div>

                    <button
                      type="submit"
                      className="btn rl-btn-accent w-100 mt-1"
                      disabled={!canSubmit}
                    >
                      {isUploading ? (
                        <>
                          <span
                            className="spinner-border spinner-border-sm me-2"
                            aria-hidden="true"
                          />
                          Yükleniyor...
                        </>
                      ) : (
                        <>
                          <i className="bi bi-send-fill me-2" aria-hidden="true" />
                          Paylaş
                        </>
                      )}
                    </button>
                  </div>
                </div>
              </form>
            )}
          </div>
        </div>
      </div>
    </AppShell>
  );
}
