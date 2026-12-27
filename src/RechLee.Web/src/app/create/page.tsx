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
  ALLOWED_AUDIO_EXTENSIONS,
  classifySelectedPostFile,
  extractVideoMetadataAndThumbnail,
  isPresetAudioUrl,
  isSafeMediaUrl,
  isValidExternalAudioUrl,
  MAX_REELS_DURATION_SECONDS,
  PRESET_AUDIO_TRACKS,
  validateAudioFile,
} from "@/lib/utils/media";

export const dynamic = "force-dynamic";

const MAX_CAPTION_LENGTH = 2200;

type MediaSourceMode = "file" | "camera";
type AudioSourceMode = "none" | "file" | "url";

function resolveCameraErrorMessage(err: unknown): string {
  if (err instanceof DOMException) {
    switch (err.name) {
      case "NotAllowedError":
      case "PermissionDeniedError":
        return "Kamera izni verilmedi. Tarayıcı ayarlarından kamera erişimine izin verip tekrar deneyiniz.";
      case "NotFoundError":
      case "DevicesNotFoundError":
        return "Cihazda kullanılabilir bir kamera bulunamadı.";
      case "NotReadableError":
      case "TrackStartError":
        return "Kamera şu anda başka bir uygulama tarafından kullanılıyor olabilir.";
      case "OverconstrainedError":
      case "ConstraintNotSatisfiedError":
        return "Seçilen kamera yönü bu cihazda desteklenmiyor.";
      default:
        return "Kamera başlatılamadı. Lütfen izinleri kontrol ediniz.";
    }
  }
  return getErrorMessage(err, "Kamera erişimi sırasında bir hata oluştu.");
}

export default function CreatePostPage() {
  const router = useRouter();
  const { user, isLoading: isAuthLoading } = useAuth();
  const { showToast } = useToast();

  const fileInputRef = useRef<HTMLInputElement | null>(null);
  const audioInputRef = useRef<HTMLInputElement | null>(null);
  const cameraVideoRef = useRef<HTMLVideoElement | null>(null);
  const cameraStreamRef = useRef<MediaStream | null>(null);
  const cameraRequestIdRef = useRef(0);
  const selectionSequenceRef = useRef(0);

  const [sourceMode, setSourceMode] = useState<MediaSourceMode>("file");
  const [facingMode, setFacingMode] = useState<"user" | "environment">("user");
  const [isCameraLoading, setIsCameraLoading] = useState(false);
  const [isCameraReady, setIsCameraReady] = useState(false);
  const [cameraError, setCameraError] = useState<string | null>(null);

  const [selectedFile, setSelectedFile] = useState<File | null>(null);
  const [fileKind, setFileKind] = useState<"video" | "photo" | null>(null);
  const [previewUrl, setPreviewUrl] = useState<string | null>(null);

  const [thumbnailBlob, setThumbnailBlob] = useState<Blob | null>(null);
  const [thumbnailPreviewUrl, setThumbnailPreviewUrl] = useState<string | null>(null);
  const [durationSeconds, setDurationSeconds] = useState<number | null>(null);
  const [isExtractingThumbnail, setIsExtractingThumbnail] = useState(false);

  const [audioMode, setAudioMode] = useState<AudioSourceMode>("none");
  const [selectedAudioFile, setSelectedAudioFile] = useState<File | null>(null);
  const [audioFilePreviewUrl, setAudioFilePreviewUrl] = useState<string | null>(null);
  const [audioFileError, setAudioFileError] = useState<string | null>(null);
  const [audioUrlInput, setAudioUrlInput] = useState("");
  const [audioUrlError, setAudioUrlError] = useState<string | null>(null);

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

  const stopCameraStream = useCallback(() => {
    cameraRequestIdRef.current += 1;
    const stream = cameraStreamRef.current;
    if (stream) {
      for (const track of stream.getTracks()) {
        track.stop();
      }
      cameraStreamRef.current = null;
    }
    if (cameraVideoRef.current) {
      cameraVideoRef.current.srcObject = null;
    }
    setIsCameraReady(false);
    setIsCameraLoading(false);
  }, []);

  const startCamera = useCallback(
    async (targetFacing: "user" | "environment") => {
      stopCameraStream();
      setCameraError(null);

      if (
        typeof navigator === "undefined" ||
        !navigator.mediaDevices ||
        !navigator.mediaDevices.getUserMedia
      ) {
        setCameraError(
          "Tarayıcınız kamera erişimini desteklemiyor veya güvenli bağlantı (HTTPS) gerekiyor.",
        );
        return;
      }

      const requestId = ++cameraRequestIdRef.current;
      setIsCameraLoading(true);

      try {
        let stream: MediaStream;
        try {
          stream = await navigator.mediaDevices.getUserMedia({
            video: { facingMode: targetFacing },
            audio: false,
          });
        } catch (primaryErr: unknown) {
          if (
            primaryErr instanceof DOMException &&
            (primaryErr.name === "OverconstrainedError" ||
              primaryErr.name === "ConstraintNotSatisfiedError")
          ) {
            stream = await navigator.mediaDevices.getUserMedia({
              video: true,
              audio: false,
            });
          } else {
            throw primaryErr;
          }
        }

        if (cameraRequestIdRef.current !== requestId) {
          for (const track of stream.getTracks()) {
            track.stop();
          }
          return;
        }

        cameraStreamRef.current = stream;
        if (cameraVideoRef.current) {
          cameraVideoRef.current.srcObject = stream;
          cameraVideoRef.current.play().catch((playErr: unknown) => {
            console.debug("Camera preview autoplay deferred:", playErr);
          });
        }
      } catch (err: unknown) {
        if (cameraRequestIdRef.current !== requestId) {
          return;
        }
        setCameraError(resolveCameraErrorMessage(err));
      } finally {
        if (cameraRequestIdRef.current === requestId) {
          setIsCameraLoading(false);
        }
      }
    },
    [stopCameraStream],
  );

  useEffect(() => {
    return () => {
      revokeMediaUrls(previewUrl, thumbnailPreviewUrl);
    };
  }, [previewUrl, revokeMediaUrls, thumbnailPreviewUrl]);

  useEffect(() => {
    return () => {
      if (audioFilePreviewUrl) {
        URL.revokeObjectURL(audioFilePreviewUrl);
      }
    };
  }, [audioFilePreviewUrl]);

  useEffect(() => {
    return () => {
      stopCameraStream();
    };
  }, [stopCameraStream]);

  const resetSelection = useCallback(() => {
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
  }, [previewUrl, revokeMediaUrls, thumbnailPreviewUrl]);

  const handleSwitchSourceMode = (nextMode: MediaSourceMode) => {
    if (nextMode === sourceMode || isUploading) {
      return;
    }

    stopCameraStream();
    setCameraError(null);
    resetSelection();
    setSourceMode(nextMode);

    if (nextMode === "camera") {
      void startCamera(facingMode);
    }
  };

  const handleFlipCamera = () => {
    if (isUploading || isCameraLoading) {
      return;
    }
    const nextFacing = facingMode === "user" ? "environment" : "user";
    setFacingMode(nextFacing);
    void startCamera(nextFacing);
  };

  const handleCapturePhoto = () => {
    const video = cameraVideoRef.current;
    if (!video || !isCameraReady || video.videoWidth <= 0 || video.videoHeight <= 0) {
      setCameraError("Kamera görüntüsü henüz hazır değil.");
      return;
    }

    const canvas = document.createElement("canvas");
    canvas.width = video.videoWidth;
    canvas.height = video.videoHeight;

    const ctx = canvas.getContext("2d");
    if (!ctx) {
      setCameraError("Fotoğraf yakalamak için tuval (canvas) başlatılamadı.");
      return;
    }

    ctx.drawImage(video, 0, 0, canvas.width, canvas.height);

    canvas.toBlob(
      (blob) => {
        if (!blob) {
          setCameraError("Fotoğraf oluşturulamadı. Lütfen yeniden deneyiniz.");
          return;
        }

        const capturedFile = new File([blob], `camera-${Date.now()}.jpg`, {
          type: "image/jpeg",
        });

        stopCameraStream();
        revokeMediaUrls(previewUrl, thumbnailPreviewUrl);

        setSelectedFile(capturedFile);
        setFileKind("photo");
        setPreviewUrl(URL.createObjectURL(capturedFile));
        setThumbnailBlob(null);
        setThumbnailPreviewUrl(null);
        setDurationSeconds(null);
        setDurationWarning(null);
        setFileError(null);
        setCameraError(null);
        setSubmitError(null);
        setFieldErrors({});
      },
      "image/jpeg",
      0.9,
    );
  };

  const handleRetakePhoto = () => {
    if (isUploading) {
      return;
    }
    resetSelection();
    void startCamera(facingMode);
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

  const clearAudioFile = () => {
    if (audioFilePreviewUrl) {
      URL.revokeObjectURL(audioFilePreviewUrl);
    }
    setSelectedAudioFile(null);
    setAudioFilePreviewUrl(null);
    setAudioFileError(null);
    if (audioInputRef.current) {
      audioInputRef.current.value = "";
    }
  };

  const handleAudioModeChange = (nextMode: AudioSourceMode) => {
    if (isUploading) {
      return;
    }
    setAudioMode(nextMode);
    setAudioFileError(null);
    setAudioUrlError(null);
    setSubmitError(null);
  };

  const handleAudioFileChange = (event: ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0];
    if (!file) {
      return;
    }

    const validationError = validateAudioFile(file);
    if (validationError) {
      clearAudioFile();
      setAudioFileError(validationError);
      return;
    }

    if (audioFilePreviewUrl) {
      URL.revokeObjectURL(audioFilePreviewUrl);
    }
    setSelectedAudioFile(file);
    setAudioFilePreviewUrl(URL.createObjectURL(file));
    setAudioFileError(null);
    setSubmitError(null);
  };

  const handleAudioUrlChange = (value: string) => {
    setAudioUrlInput(value);
    const trimmed = value.trim();
    if (trimmed.length === 0) {
      setAudioUrlError(null);
      return;
    }
    if (!isPresetAudioUrl(trimmed) && !isValidExternalAudioUrl(trimmed)) {
      setAudioUrlError(
        "Yalnızca hazır müzikler veya güvenli https:// ses URL'leri desteklenir.",
      );
      return;
    }
    setAudioUrlError(null);
  };

  const handleSelectPresetTrack = (url: string) => {
    setAudioMode("url");
    setAudioUrlInput(url);
    setAudioUrlError(null);
    setSubmitError(null);
  };

  const trimmedAudioUrl = audioUrlInput.trim();
  const isAudioUrlInputValid =
    trimmedAudioUrl.length > 0 &&
    (isPresetAudioUrl(trimmedAudioUrl) || isValidExternalAudioUrl(trimmedAudioUrl));
  const safeAudioUrlPreview =
    isAudioUrlInputValid && isSafeMediaUrl(trimmedAudioUrl) ? trimmedAudioUrl : null;

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setSubmitError(null);
    setFieldErrors({});

    if (!selectedFile || !fileKind) {
      setFileError(
        sourceMode === "camera"
          ? "Paylaşmadan önce kameradan fotoğraf çekiniz."
          : "Lütfen paylaşmak için bir fotoğraf veya Reels videosu seçiniz.",
      );
      return;
    }

    if (fileKind === "video") {
      if (!thumbnailBlob) {
        setFileError("Video için ilk kare thumbnail henüz hazır değil.");
        return;
      }
      if (
        !durationSeconds ||
        durationSeconds <= 0 ||
        durationSeconds > MAX_REELS_DURATION_SECONDS
      ) {
        setDurationWarning(
          `Reels video süresi 1 ile ${MAX_REELS_DURATION_SECONDS} saniye arasında olmalıdır.`,
        );
        return;
      }
    }

    if (audioMode === "file") {
      if (!selectedAudioFile) {
        setAudioFileError(
          "Lütfen bir ses dosyası seçiniz veya müzik seçeneğini 'Yok' olarak değiştiriniz.",
        );
        return;
      }
      const audioErr = validateAudioFile(selectedAudioFile);
      if (audioErr) {
        setAudioFileError(audioErr);
        return;
      }
    } else if (audioMode === "url") {
      if (!isAudioUrlInputValid) {
        setAudioUrlError(
          "Geçerli bir hazır müzik seçiniz veya güvenli https:// ses URL'si giriniz.",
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

    // İsteğe bağlı müzik: yalnızca audioFile VEYA audioUrl gönderilir
    if (audioMode === "file" && selectedAudioFile) {
      formData.append("audioFile", selectedAudioFile);
    } else if (audioMode === "url" && isAudioUrlInputValid) {
      formData.append("audioUrl", trimmedAudioUrl);
    }

    setIsUploading(true);
    try {
      await postsApi.create(formData);
      stopCameraStream();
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
  const serverAudioError =
    getFieldError(fieldErrors, "audioFile") ?? getFieldError(fieldErrors, "audioUrl");

  const hasAudioBlockingError =
    (audioMode === "file" && (!selectedAudioFile || Boolean(audioFileError))) ||
    (audioMode === "url" && (!isAudioUrlInputValid || Boolean(audioUrlError)));

  const canSubmit =
    Boolean(selectedFile) &&
    Boolean(fileKind) &&
    !isExtractingThumbnail &&
    !isUploading &&
    !fileError &&
    !durationWarning &&
    !hasAudioBlockingError &&
    (fileKind === "photo" || (Boolean(thumbnailBlob) && Boolean(durationSeconds)));

  return (
    <AppShell>
      <div className="container py-4">
        <div className="row justify-content-center">
          <div className="col-12 col-lg-10 col-xl-9">
            <header className="mb-4">
              <h1 className="h3 fw-bold mb-1">Yeni İçerik Paylaş</h1>
              <p className="text-secondary small mb-0">
                Dikey Reels videosu (.mp4, .webm — maks 50 MB / 180 sn) veya fotoğraf
                (.jpg, .png, .webp — maks 10 MB) yükleyebilir, kameradan anlık fotoğraf
                çekip arka plan müziği ekleyebilirsin.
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
                  {/* Sol Kolon: Dosya Seçimi veya Anlık Kamera */}
                  <div className="col-12 col-md-6 d-flex flex-column align-items-center">
                    {/* Mod Sekmeleri */}
                    <div
                      className="btn-group w-100 mb-3"
                      role="tablist"
                      aria-label="Medya kaynağı seçimi"
                    >
                      <button
                        type="button"
                        role="tab"
                        aria-selected={sourceMode === "file"}
                        className={`btn rl-btn-touch ${
                          sourceMode === "file" ? "rl-btn-accent" : "btn-outline-secondary"
                        }`}
                        onClick={() => handleSwitchSourceMode("file")}
                        disabled={isUploading}
                      >
                        <i className="bi bi-folder2-open me-2" aria-hidden="true" />
                        Dosya Seç
                      </button>
                      <button
                        type="button"
                        role="tab"
                        aria-selected={sourceMode === "camera"}
                        className={`btn rl-btn-touch ${
                          sourceMode === "camera"
                            ? "rl-btn-accent"
                            : "btn-outline-secondary"
                        }`}
                        onClick={() => handleSwitchSourceMode("camera")}
                        disabled={isUploading}
                      >
                        <i className="bi bi-camera-fill me-2" aria-hidden="true" />
                        Anlık Fotoğraf Çek
                      </button>
                    </div>

                    <input
                      ref={fileInputRef}
                      id="postMediaFile"
                      type="file"
                      accept=".mp4,.webm,.jpg,.jpeg,.png,.webp,video/mp4,video/webm,image/jpeg,image/png,image/webp"
                      className="d-none"
                      onChange={handleInputChange}
                      disabled={isUploading}
                    />

                    {sourceMode === "file" ? (
                      !selectedFile || !previewUrl ? (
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
                      )
                    ) : selectedFile && previewUrl ? (
                      <div className="w-100 d-flex flex-column align-items-center gap-3">
                        <div className="rl-preview-frame-916 position-relative">
                          <img
                            src={previewUrl}
                            alt="Kameradan çekilen fotoğraf önizlemesi"
                            className="rl-media-cover"
                          />
                        </div>

                        <div className="d-flex align-items-center justify-content-between w-100 gap-2">
                          <span className="small text-success d-inline-flex align-items-center gap-1">
                            <i className="bi bi-check-circle-fill" aria-hidden="true" />
                            Fotoğraf hazır
                          </span>
                          <button
                            type="button"
                            className="btn btn-outline-light btn-sm rl-btn-touch"
                            onClick={handleRetakePhoto}
                            disabled={isUploading}
                          >
                            <i className="bi bi-arrow-repeat me-1" aria-hidden="true" />
                            Yeniden Çek
                          </button>
                        </div>
                      </div>
                    ) : (
                      <div className="w-100 d-flex flex-column align-items-center gap-3">
                        <div className="rl-preview-frame-916 position-relative d-flex align-items-center justify-content-center">
                          {cameraError ? (
                            <div className="p-4 text-center">
                              <i
                                className="bi bi-camera-video-off fs-1 text-danger d-block mb-3"
                                aria-hidden="true"
                              />
                              <p className="small text-light mb-3">{cameraError}</p>
                              <button
                                type="button"
                                className="btn rl-btn-accent btn-sm px-3"
                                onClick={() => void startCamera(facingMode)}
                              >
                                Tekrar Dene
                              </button>
                            </div>
                          ) : (
                            <>
                              <video
                                ref={cameraVideoRef}
                                playsInline
                                muted
                                autoPlay
                                onLoadedMetadata={() => setIsCameraReady(true)}
                                onCanPlay={() => setIsCameraReady(true)}
                                className={`rl-media-cover ${
                                  facingMode === "user" ? "rl-camera-mirror" : ""
                                }`}
                              />
                              {isCameraLoading || !isCameraReady ? (
                                <div className="rl-camera-overlay d-flex flex-column align-items-center justify-content-center text-secondary p-3">
                                  <span
                                    className="spinner-border text-info mb-2"
                                    aria-hidden="true"
                                  />
                                  <span className="small">Kamera hazırlanıyor...</span>
                                </div>
                              ) : null}
                            </>
                          )}
                        </div>

                        <div className="d-flex align-items-center justify-content-center gap-2 w-100 flex-wrap">
                          <button
                            type="button"
                            className="btn btn-outline-light rl-btn-touch px-3"
                            onClick={handleFlipCamera}
                            disabled={isCameraLoading || isUploading}
                            aria-label="Kamerayı çevir (ön/arka)"
                          >
                            <i className="bi bi-arrow-left-right me-2" aria-hidden="true" />
                            Kamera Çevir
                          </button>

                          <button
                            type="button"
                            className="btn rl-btn-accent px-4"
                            onClick={handleCapturePhoto}
                            disabled={
                              !isCameraReady ||
                              isCameraLoading ||
                              Boolean(cameraError) ||
                              isUploading
                            }
                          >
                            <i className="bi bi-camera-fill me-2" aria-hidden="true" />
                            Fotoğraf Çek
                          </button>
                        </div>
                      </div>
                    )}
                  </div>

                  {/* Sağ Kolon: Video Thumbnail + Müzik Ekle + Açıklama + Gönder */}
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

                    {/* İsteğe Bağlı Müzik Ekleme Bölümü */}
                    <section
                      aria-label="Müzik ekle"
                      className="rl-surface-elevated rounded-3 p-3"
                    >
                      <div className="d-flex align-items-center justify-content-between mb-2">
                        <span className="small fw-semibold d-inline-flex align-items-center gap-2">
                          <i
                            className="bi bi-music-note-beamed text-info"
                            aria-hidden="true"
                          />
                          Müzik Ekle (İsteğe Bağlı)
                        </span>
                        <span className="small text-secondary">Maks 15 MB</span>
                      </div>

                      <div
                        className="btn-group btn-group-sm w-100 mb-3"
                        role="tablist"
                        aria-label="Müzik kaynağı seçimi"
                      >
                        <button
                          type="button"
                          role="tab"
                          aria-selected={audioMode === "none"}
                          className={`btn rl-btn-touch ${
                            audioMode === "none" ? "rl-btn-accent" : "btn-outline-secondary"
                          }`}
                          onClick={() => handleAudioModeChange("none")}
                          disabled={isUploading}
                        >
                          Yok
                        </button>
                        <button
                          type="button"
                          role="tab"
                          aria-selected={audioMode === "file"}
                          className={`btn rl-btn-touch ${
                            audioMode === "file" ? "rl-btn-accent" : "btn-outline-secondary"
                          }`}
                          onClick={() => handleAudioModeChange("file")}
                          disabled={isUploading}
                        >
                          Ses Dosyası Yükle
                        </button>
                        <button
                          type="button"
                          role="tab"
                          aria-selected={audioMode === "url"}
                          className={`btn rl-btn-touch ${
                            audioMode === "url" ? "rl-btn-accent" : "btn-outline-secondary"
                          }`}
                          onClick={() => handleAudioModeChange("url")}
                          disabled={isUploading}
                        >
                          Hazır Müzik / URL
                        </button>
                      </div>

                      {serverAudioError ? (
                        <div className="alert alert-danger small py-2 mb-2" role="alert">
                          {serverAudioError}
                        </div>
                      ) : null}

                      {audioMode === "none" ? (
                        <p className="small text-secondary mb-0">
                          Fotoğraf veya videona arka plan müziği eklemek için yukarıdan bir
                          seçenek belirleyebilirsin.
                        </p>
                      ) : audioMode === "file" ? (
                        <div>
                          <input
                            ref={audioInputRef}
                            id="postAudioFile"
                            type="file"
                            accept={`${ALLOWED_AUDIO_EXTENSIONS.join(",")},audio/mpeg,audio/mp3,audio/wav,audio/x-wav,audio/mp4,audio/x-m4a,audio/aac`}
                            className="d-none"
                            onChange={handleAudioFileChange}
                            disabled={isUploading}
                          />

                          {!selectedAudioFile || !audioFilePreviewUrl ? (
                            <div className="d-flex flex-column gap-2">
                              <button
                                type="button"
                                className="btn btn-outline-light rl-btn-touch w-100"
                                onClick={() => audioInputRef.current?.click()}
                                disabled={isUploading}
                              >
                                <i className="bi bi-file-earmark-music me-2" aria-hidden="true" />
                                Ses Dosyası Seç (.mp3, .wav, .m4a)
                              </button>
                              <p className="small text-secondary mb-0">
                                Yalnızca .mp3, .wav veya .m4a ses dosyaları (en fazla 15 MB).
                              </p>
                            </div>
                          ) : (
                            <div className="d-flex flex-column gap-2">
                              <div className="d-flex align-items-center justify-content-between gap-2">
                                <span className="small text-truncate fw-medium">
                                  <i
                                    className="bi bi-music-note me-1 text-info"
                                    aria-hidden="true"
                                  />
                                  {selectedAudioFile.name}
                                </span>
                                <button
                                  type="button"
                                  className="btn btn-outline-secondary btn-sm rl-btn-touch flex-shrink-0"
                                  onClick={clearAudioFile}
                                  disabled={isUploading}
                                >
                                  Temizle
                                </button>
                              </div>
                              <audio
                                controls
                                src={audioFilePreviewUrl}
                                className="w-100"
                                preload="metadata"
                              />
                            </div>
                          )}

                          {audioFileError ? (
                            <div className="text-danger small mt-2" role="alert">
                              {audioFileError}
                            </div>
                          ) : null}
                        </div>
                      ) : (
                        <div className="d-flex flex-column gap-2">
                          <div className="d-flex flex-wrap gap-2">
                            {PRESET_AUDIO_TRACKS.map((track) => {
                              const isSelected = trimmedAudioUrl === track.url;
                              return (
                                <button
                                  key={track.id}
                                  type="button"
                                  className={`btn btn-sm rl-btn-touch d-inline-flex align-items-center gap-1 ${
                                    isSelected
                                      ? "btn-info text-dark fw-semibold"
                                      : "btn-outline-light"
                                  }`}
                                  onClick={() => handleSelectPresetTrack(track.url)}
                                  disabled={isUploading}
                                >
                                  <i className="bi bi-vinyl-fill" aria-hidden="true" />
                                  <span>{track.title}</span>
                                </button>
                              );
                            })}
                          </div>

                          <div>
                            <label
                              htmlFor="postAudioUrl"
                              className="form-label small text-secondary mb-1"
                            >
                              Veya harici HTTPS ses bağlantısı gir
                            </label>
                            <input
                              id="postAudioUrl"
                              type="url"
                              className={`form-control rl-input ${
                                audioUrlError ? "is-invalid" : ""
                              }`}
                              placeholder="https://ornek.com/muzik.mp3"
                              value={audioUrlInput}
                              onChange={(e) => handleAudioUrlChange(e.target.value)}
                              disabled={isUploading}
                            />
                            {audioUrlError ? (
                              <div className="invalid-feedback">{audioUrlError}</div>
                            ) : null}
                          </div>

                          {safeAudioUrlPreview ? (
                            <audio
                              key={safeAudioUrlPreview}
                              controls
                              src={safeAudioUrlPreview}
                              className="w-100 mt-1"
                              preload="metadata"
                            />
                          ) : null}
                        </div>
                      )}
                    </section>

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
                        rows={4}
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
