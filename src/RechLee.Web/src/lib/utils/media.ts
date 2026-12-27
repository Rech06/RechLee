export const MAX_PHOTO_BYTES = 10 * 1024 * 1024;
export const MAX_VIDEO_BYTES = 50 * 1024 * 1024;
export const MAX_AVATAR_BYTES = 5 * 1024 * 1024;
export const MAX_AUDIO_BYTES = 15 * 1024 * 1024;
export const MAX_REELS_DURATION_SECONDS = 180;

export const ALLOWED_AUDIO_EXTENSIONS = [".mp3", ".wav", ".m4a"] as const;

const ALLOWED_IMAGE_EXTENSIONS = new Set([".jpg", ".jpeg", ".png", ".webp"]);
const ALLOWED_VIDEO_EXTENSIONS = new Set([".mp4", ".webm"]);
const ALLOWED_AUDIO_EXTENSION_SET = new Set<string>(ALLOWED_AUDIO_EXTENSIONS);
const ALLOWED_IMAGE_MIME = new Set(["image/jpeg", "image/png", "image/webp"]);
const ALLOWED_VIDEO_MIME = new Set(["video/mp4", "video/webm"]);
const ALLOWED_AUDIO_MIME = new Set([
  "audio/mpeg",
  "audio/mp3",
  "audio/wav",
  "audio/x-wav",
  "audio/wave",
  "audio/mp4",
  "audio/x-m4a",
  "audio/m4a",
  "audio/aac",
]);

export interface PresetAudioTrack {
  id: string;
  title: string;
  subtitle: string;
  url: string;
}

export const PRESET_AUDIO_TRACKS: readonly PresetAudioTrack[] = [
  {
    id: "chill-beat",
    title: "Chill Beat",
    subtitle: "Lo-fi sıcak ritim",
    url: "/audio/chill-beat.wav",
  },
  {
    id: "synth-pulse",
    title: "Synth Pulse",
    subtitle: "Enerjik arpej",
    url: "/audio/synth-pulse.wav",
  },
  {
    id: "ambient-loop",
    title: "Ambient Loop",
    subtitle: "Atmosferik akor",
    url: "/audio/ambient-loop.wav",
  },
];

export function getFileExtension(fileName: string): string {
  const dotIndex = fileName.lastIndexOf(".");
  return dotIndex >= 0 ? fileName.slice(dotIndex).toLowerCase() : "";
}

export function isSvgFile(file: File): boolean {
  const ext = getFileExtension(file.name);
  return (
    ext === ".svg" ||
    ext === ".svgz" ||
    file.type.toLowerCase().includes("svg")
  );
}

export function classifySelectedPostFile(file: File): {
  kind: "video" | "photo" | "invalid";
  error?: string;
} {
  if (isSvgFile(file)) {
    return {
      kind: "invalid",
      error: "SVG dosyaları güvenlik nedeniyle yasaktır.",
    };
  }

  const ext = getFileExtension(file.name);
  const mime = file.type.toLowerCase();

  if (ALLOWED_VIDEO_EXTENSIONS.has(ext) || ALLOWED_VIDEO_MIME.has(mime)) {
    if (!ALLOWED_VIDEO_EXTENSIONS.has(ext) || (mime && !ALLOWED_VIDEO_MIME.has(mime))) {
      return {
        kind: "invalid",
        error: "Yalnızca .mp4 veya .webm video dosyaları yüklenebilir.",
      };
    }
    if (file.size <= 0) {
      return { kind: "invalid", error: "Seçilen video dosyası boş olamaz." };
    }
    if (file.size > MAX_VIDEO_BYTES) {
      return {
        kind: "invalid",
        error: "Reels video boyutu en fazla 50 MB olabilir.",
      };
    }
    return { kind: "video" };
  }

  if (ALLOWED_IMAGE_EXTENSIONS.has(ext) || ALLOWED_IMAGE_MIME.has(mime)) {
    if (!ALLOWED_IMAGE_EXTENSIONS.has(ext) || (mime && !ALLOWED_IMAGE_MIME.has(mime))) {
      return {
        kind: "invalid",
        error: "Yalnızca .jpg, .jpeg, .png veya .webp görseller yüklenebilir.",
      };
    }
    if (file.size <= 0) {
      return { kind: "invalid", error: "Seçilen fotoğraf dosyası boş olamaz." };
    }
    if (file.size > MAX_PHOTO_BYTES) {
      return {
        kind: "invalid",
        error: "Fotoğraf boyutu en fazla 10 MB olabilir.",
      };
    }
    return { kind: "photo" };
  }

  return {
    kind: "invalid",
    error: "Yalnızca .mp4, .webm, .jpg, .jpeg, .png ve .webp dosyaları desteklenir.",
  };
}

export function validateAvatarFile(file: File): string | null {
  if (isSvgFile(file)) {
    return "SVG dosyaları güvenlik nedeniyle yasaktır.";
  }

  const ext = getFileExtension(file.name);
  const mime = file.type.toLowerCase();
  if (!ALLOWED_IMAGE_EXTENSIONS.has(ext) || (mime && !ALLOWED_IMAGE_MIME.has(mime))) {
    return "Profil fotoğrafı yalnızca .jpg, .jpeg, .png veya .webp olabilir.";
  }

  if (file.size <= 0) {
    return "Seçilen dosya boş olamaz.";
  }

  if (file.size > MAX_AVATAR_BYTES) {
    return "Profil fotoğrafı en fazla 5 MB olabilir.";
  }

  return null;
}

export function validateAudioFile(file: File): string | null {
  if (isSvgFile(file)) {
    return "SVG dosyaları güvenlik nedeniyle yasaktır.";
  }

  const ext = getFileExtension(file.name);
  const mime = file.type.toLowerCase();
  if (!ALLOWED_AUDIO_EXTENSION_SET.has(ext) || (mime && !ALLOWED_AUDIO_MIME.has(mime))) {
    return "Ses dosyası yalnızca .mp3, .wav veya .m4a olabilir.";
  }

  if (file.size <= 0) {
    return "Seçilen ses dosyası boş olamaz.";
  }

  if (file.size > MAX_AUDIO_BYTES) {
    return "Ses dosyası en fazla 15 MB olabilir.";
  }

  return null;
}

function hasUnsafeUrlSequences(value: string): boolean {
  const lower = value.toLowerCase();
  return (
    /[\r\n\0]/.test(value) ||
    value.includes("\\") ||
    value.includes("..") ||
    lower.includes("%2e") ||
    lower.startsWith("//") ||
    lower.includes("javascript:") ||
    lower.includes("data:") ||
    lower.includes("vbscript:")
  );
}

export function isPresetAudioUrl(value: string | null | undefined): boolean {
  if (!value) {
    return false;
  }
  const trimmed = value.trim();
  return PRESET_AUDIO_TRACKS.some((track) => track.url === trimmed);
}

export function isValidExternalAudioUrl(value: string | null | undefined): boolean {
  if (!value) {
    return false;
  }

  const trimmed = value.trim();
  if (trimmed.length === 0 || hasUnsafeUrlSequences(trimmed)) {
    return false;
  }

  if (!URL.canParse(trimmed)) {
    return false;
  }

  const parsed = new URL(trimmed);
  return (
    parsed.protocol === "https:" &&
    parsed.hostname.length > 0 &&
    !parsed.pathname.includes("..")
  );
}

export function isSafeMediaUrl(url: string | null | undefined): url is string {
  if (!url) {
    return false;
  }

  const trimmed = url.trim();
  if (trimmed.length === 0 || hasUnsafeUrlSequences(trimmed)) {
    return false;
  }

  if (trimmed.startsWith("/api/") || trimmed.startsWith("/audio/")) {
    return true;
  }

  if (trimmed.toLowerCase().startsWith("blob:")) {
    return URL.canParse(trimmed) && new URL(trimmed).protocol === "blob:";
  }

  if (URL.canParse(trimmed)) {
    const parsed = new URL(trimmed);
    return (
      (parsed.protocol === "https:" || parsed.protocol === "http:") &&
      !parsed.pathname.includes("..")
    );
  }

  return false;
}

export interface ExtractedVideoInfo {
  thumbnailBlob: Blob;
  thumbnailPreviewUrl: string;
  durationSeconds: number;
  rawDurationSeconds: number;
}

export function extractVideoMetadataAndThumbnail(
  file: File,
): Promise<ExtractedVideoInfo> {
  return new Promise((resolve, reject) => {
    const videoUrl = URL.createObjectURL(file);
    const video = document.createElement("video");
    video.muted = true;
    video.playsInline = true;
    video.preload = "auto";
    video.src = videoUrl;

    let settled = false;

    const cleanup = () => {
      video.removeAttribute("src");
      video.load();
      URL.revokeObjectURL(videoUrl);
    };

    const fail = (message: string) => {
      if (settled) {
        return;
      }
      settled = true;
      cleanup();
      reject(new Error(message));
    };

    video.onerror = () => {
      fail("Video dosyası tarayıcıda okunamadı. Geçerli bir MP4/WebM seçiniz.");
    };

    video.onloadeddata = () => {
      const seekTime =
        Number.isFinite(video.duration) && video.duration > 0.1
          ? Math.min(0.1, video.duration / 4)
          : 0;

      if (seekTime > 0 && Math.abs(video.currentTime - seekTime) > 0.01) {
        video.currentTime = seekTime;
      } else {
        captureFrame();
      }
    };

    video.onseeked = () => {
      captureFrame();
    };

    function captureFrame() {
      if (settled) {
        return;
      }

      const rawDuration = Number.isFinite(video.duration) ? video.duration : 1;
      const durationSeconds = Math.max(1, Math.round(rawDuration));

      const sourceWidth = video.videoWidth || 720;
      const sourceHeight = video.videoHeight || 1280;
      const maxDimension = 720;
      const scale = Math.min(1, maxDimension / Math.max(sourceWidth, sourceHeight));

      const canvas = document.createElement("canvas");
      canvas.width = Math.max(1, Math.round(sourceWidth * scale));
      canvas.height = Math.max(1, Math.round(sourceHeight * scale));

      const ctx = canvas.getContext("2d");
      if (!ctx) {
        fail("Thumbnail oluşturmak için tuval (canvas) başlatılamadı.");
        return;
      }

      ctx.drawImage(video, 0, 0, canvas.width, canvas.height);

      canvas.toBlob(
        (blob) => {
          if (!blob) {
            fail("Videodan ilk kare thumbnail görüntüsü çıkarılamadı.");
            return;
          }
          settled = true;
          const thumbnailPreviewUrl = URL.createObjectURL(blob);
          cleanup();
          resolve({
            thumbnailBlob: blob,
            thumbnailPreviewUrl,
            durationSeconds,
            rawDurationSeconds: rawDuration,
          });
        },
        "image/jpeg",
        0.86,
      );
    }
  });
}
