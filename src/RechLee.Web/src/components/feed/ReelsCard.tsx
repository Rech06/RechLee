"use client";

import Link from "next/link";
import { useEffect, useRef, useState } from "react";
import { Avatar } from "@/components/ui/Avatar";
import {
  formatCompactCount,
  formatDuration,
  formatRelativeTime,
} from "@/lib/utils/format";
import { isSafeMediaUrl } from "@/lib/utils/media";
import type { PostDto } from "@/types/api";

interface ReelsCardProps {
  post: PostDto;
  index: number;
  isActive: boolean;
  shouldMountVideo: boolean;
  isMuted: boolean;
  currentUserId: string | null;
  onToggleMute: () => void;
  onForceMute: () => void;
  onToggleLike: (post: PostDto) => void;
  onFollowAuthor: (post: PostDto) => void;
  onOpenComments: (post: PostDto) => void;
  onShare: (post: PostDto) => void;
  onRequestDelete: (post: PostDto) => void;
}

export function ReelsCard({
  post,
  index,
  isActive,
  shouldMountVideo,
  isMuted,
  currentUserId,
  onToggleMute,
  onForceMute,
  onToggleLike,
  onFollowAuthor,
  onOpenComments,
  onShare,
  onRequestDelete,
}: ReelsCardProps) {
  const videoRef = useRef<HTMLVideoElement | null>(null);
  const audioRef = useRef<HTMLAudioElement | null>(null);
  const flashTimerRef = useRef<ReturnType<typeof setTimeout> | null>(null);

  const [isManuallyPaused, setIsManuallyPaused] = useState(false);
  const [flashIcon, setFlashIcon] = useState<"play" | "pause" | null>(null);
  const [mediaFailed, setMediaFailed] = useState(false);
  const [posterFailed, setPosterFailed] = useState(false);
  const [audioFailed, setAudioFailed] = useState(false);

  const isVideo = post.mediaType === "ReelsVideo";
  const isOwner = currentUserId !== null && currentUserId === post.author.id;
  const safeMediaUrl = isSafeMediaUrl(post.mediaUrl) ? post.mediaUrl : null;
  const safeThumbnailUrl = isSafeMediaUrl(post.thumbnailUrl)
    ? post.thumbnailUrl
    : null;
  const safeAudioUrl = isSafeMediaUrl(post.audioUrl) ? post.audioUrl : null;
  const hasAudio = safeAudioUrl !== null && !audioFailed;
  const isPlayable = isVideo || hasAudio;

  useEffect(() => {
    setMediaFailed(false);
    setPosterFailed(false);
    setAudioFailed(false);
  }, [post.id]);

  useEffect(() => {
    if (!isActive) {
      setIsManuallyPaused(false);
    }
  }, [isActive]);

  useEffect(() => {
    const video = videoRef.current;
    if (!isVideo || !video) {
      return;
    }

    video.muted = isMuted;

    if (isActive && shouldMountVideo && !isManuallyPaused) {
      const playPromise = video.play();
      if (playPromise !== undefined) {
        playPromise.catch((err: unknown) => {
          if (!isMuted) {
            onForceMute();
            video.muted = true;
            video.play().catch((mutedErr: unknown) => {
              console.debug("Muted autoplay also blocked:", mutedErr);
              setIsManuallyPaused(true);
            });
          } else {
            console.debug("Video autoplay prevented by browser:", err);
            setIsManuallyPaused(true);
          }
        });
      }
    } else {
      video.pause();
    }
  }, [isActive, shouldMountVideo, isManuallyPaused, isMuted, isVideo, onForceMute]);

  useEffect(() => {
    const audio = audioRef.current;
    if (!hasAudio || !audio) {
      return;
    }

    audio.muted = isMuted;

    if (isActive && !isManuallyPaused) {
      const playPromise = audio.play();
      if (playPromise !== undefined) {
        playPromise.catch((err: unknown) => {
          if (!isMuted) {
            onForceMute();
            audio.muted = true;
            audio.play().catch((mutedErr: unknown) => {
              console.debug("Muted audio autoplay also blocked:", mutedErr);
              setIsManuallyPaused(true);
            });
          } else {
            console.debug("Audio autoplay prevented by browser:", err);
            setIsManuallyPaused(true);
          }
        });
      }
    } else {
      audio.pause();
    }
  }, [hasAudio, isActive, isManuallyPaused, isMuted, onForceMute]);

  useEffect(() => {
    return () => {
      if (flashTimerRef.current) {
        clearTimeout(flashTimerRef.current);
      }
    };
  }, []);

  const triggerFlash = (kind: "play" | "pause") => {
    if (flashTimerRef.current) {
      clearTimeout(flashTimerRef.current);
    }
    setFlashIcon(kind);
    flashTimerRef.current = setTimeout(() => {
      setFlashIcon(null);
    }, 650);
  };

  const handleMediaTap = () => {
    if (!isPlayable) {
      return;
    }
    setIsManuallyPaused((prev) => {
      const nextPaused = !prev;
      triggerFlash(nextPaused ? "pause" : "play");
      return nextPaused;
    });
  };

  return (
    <div className="rl-reels-stage-wrap" data-post-index={index}>
      {/* 9:16 Dikey Medya Sahnesi */}
      <div className="rl-reels-stage">
        {isVideo ? (
          shouldMountVideo && safeMediaUrl && !mediaFailed ? (
            <video
              ref={videoRef}
              src={safeMediaUrl}
              poster={!posterFailed && safeThumbnailUrl ? safeThumbnailUrl : undefined}
              playsInline
              loop
              muted={isMuted}
              preload="metadata"
              className="rl-media-cover rl-media-interactive"
              onClick={handleMediaTap}
              onError={() => setMediaFailed(true)}
            />
          ) : safeThumbnailUrl && !posterFailed ? (
            <img
              src={safeThumbnailUrl}
              alt={post.caption ?? `@${post.author.userName} Reels videosu`}
              className="rl-media-cover"
              onError={() => setPosterFailed(true)}
            />
          ) : (
            <div
              className="w-100 h-100 d-flex flex-column align-items-center justify-content-center p-4 text-center text-secondary rl-media-interactive"
              onClick={handleMediaTap}
            >
              <i className="bi bi-film rl-media-fallback-icon mb-2" aria-hidden="true" />
              <p className="small mb-1 text-light fw-semibold">
                @{post.author.userName}
              </p>
              <p className="small mb-0">Video önizlemesi şu anda kullanılamıyor.</p>
            </div>
          )
        ) : safeMediaUrl && !mediaFailed ? (
          <img
            src={safeMediaUrl}
            alt={post.caption ?? `@${post.author.userName} fotoğraf paylaşımı`}
            className={`rl-media-cover ${isPlayable ? "rl-media-interactive" : ""}`}
            onClick={isPlayable ? handleMediaTap : undefined}
            onError={() => setMediaFailed(true)}
          />
        ) : (
          <div
            className={`w-100 h-100 d-flex flex-column align-items-center justify-content-center p-4 text-center text-secondary ${
              isPlayable ? "rl-media-interactive" : ""
            }`}
            onClick={isPlayable ? handleMediaTap : undefined}
          >
            <i className="bi bi-image rl-media-fallback-icon mb-2" aria-hidden="true" />
            <p className="small mb-1 text-light fw-semibold">
              @{post.author.userName}
            </p>
            <p className="small mb-0">Fotoğraf yüklenemedi.</p>
          </div>
        )}

        {hasAudio ? (
          <audio
            ref={audioRef}
            src={safeAudioUrl}
            loop
            muted={isMuted}
            preload="metadata"
            onError={() => setAudioFailed(true)}
          />
        ) : null}

        {/* Oynat / Duraklat Geçici İkonu */}
        {flashIcon || (isPlayable && isManuallyPaused && isActive) ? (
          <div className="rl-play-flash" aria-hidden="true">
            <i
              className={`bi ${
                flashIcon === "pause" || (isManuallyPaused && !flashIcon)
                  ? "bi-play-fill"
                  : "bi-pause-fill"
              }`}
            />
          </div>
        ) : null}

        {/* Alt Yazar Bilgisi & Açıklama Katmanı */}
        <div className="rl-reels-gradient-bottom">
          <div className="d-flex align-items-center gap-2 mb-2 flex-wrap">
            <Link
              href={`/profile/${encodeURIComponent(post.author.userName)}`}
              className="fw-bold text-white text-decoration-none"
            >
              @{post.author.userName}
            </Link>
            <span className="badge rounded-pill text-bg-dark border border-secondary-subtle">
              {isVideo
                ? `Reels ${post.durationSeconds ? `· ${formatDuration(post.durationSeconds)}` : ""}`
                : "Fotoğraf"}
            </span>
            <span className="small text-white-50">
              {formatRelativeTime(post.createdAt)}
            </span>
          </div>

          {hasAudio ? (
            <div className="mb-2">
              <span className="rl-music-badge badge rounded-pill d-inline-flex align-items-center gap-1">
                <i className="bi bi-music-note-beamed" aria-hidden="true" />
                <span>Arka Plan Müziği</span>
                {isActive && isMuted ? (
                  <span className="opacity-75">· Sessiz</span>
                ) : null}
              </span>
            </div>
          ) : null}

          {post.caption ? (
            <p className="mb-0 small text-white rl-caption-clamp text-break">
              {post.caption}
            </p>
          ) : null}
        </div>
      </div>

      {/* Sağ Dikey Etkileşim Rayı */}
      <div className="rl-action-rail">
        {/* Yazar Avatarı + Hızlı Takip */}
        <div className="d-flex flex-column align-items-center position-relative mb-1">
          <Link
            href={`/profile/${encodeURIComponent(post.author.userName)}`}
            aria-label={`${post.author.displayName} profiline git`}
            className="text-decoration-none"
          >
            <Avatar
              src={post.author.avatarUrl}
              displayName={post.author.displayName}
              userName={post.author.userName}
              size="md"
            />
          </Link>

          {!isOwner && !post.author.isFollowingByMe ? (
            <button
              type="button"
              className="rl-follow-hit-area"
              onClick={() => onFollowAuthor(post)}
              aria-label={`@${post.author.userName} kullanıcısını takip et`}
            >
              <span className="rl-follow-plus-badge" aria-hidden="true">
                <i className="bi bi-plus-lg" />
              </span>
            </button>
          ) : null}
        </div>

        {/* Beğeni */}
        <div className="d-flex flex-column align-items-center gap-1">
          <button
            type="button"
            className={`rl-rail-btn ${post.stats.isLikedByMe ? "rl-rail-btn-liked" : ""}`}
            onClick={() => onToggleLike(post)}
            aria-label={
              post.stats.isLikedByMe ? "Beğeniyi geri al" : "Gönderiyi beğen"
            }
          >
            <i
              className={`bi ${
                post.stats.isLikedByMe ? "bi-heart-fill" : "bi-heart"
              }`}
              aria-hidden="true"
            />
          </button>
          <span className="small fw-semibold text-white">
            {formatCompactCount(post.stats.likeCount)}
          </span>
        </div>

        {/* Yorumlar */}
        <div className="d-flex flex-column align-items-center gap-1">
          <button
            type="button"
            className="rl-rail-btn"
            onClick={() => onOpenComments(post)}
            aria-label={`Yorumları aç (${post.stats.commentCount})`}
          >
            <i className="bi bi-chat-dots-fill" aria-hidden="true" />
          </button>
          <span className="small fw-semibold text-white">
            {formatCompactCount(post.stats.commentCount)}
          </span>
        </div>

        {/* Paylaş */}
        <div className="d-flex flex-column align-items-center gap-1">
          <button
            type="button"
            className="rl-rail-btn"
            onClick={() => onShare(post)}
            aria-label="Gönderi bağlantısını paylaş"
          >
            <i className="bi bi-share-fill" aria-hidden="true" />
          </button>
          <span className="small text-white-50">Paylaş</span>
        </div>

        {/* Ses Kontrolü */}
        {isPlayable ? (
          <button
            type="button"
            className="rl-rail-btn"
            onClick={onToggleMute}
            aria-label={isMuted ? "Sesi aç" : "Sesi kapat"}
          >
            <i
              className={`bi ${
                isMuted ? "bi-volume-mute-fill" : "bi-volume-up-fill"
              }`}
              aria-hidden="true"
            />
          </button>
        ) : null}

        {/* Sahip İçin Gönderi Sil */}
        {isOwner ? (
          <button
            type="button"
            className="rl-rail-btn text-danger"
            onClick={() => onRequestDelete(post)}
            aria-label="Gönderiyi sil"
          >
            <i className="bi bi-trash3-fill" aria-hidden="true" />
          </button>
        ) : null}
      </div>
    </div>
  );
}
