"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { useAuth } from "@/components/providers/AuthProvider";
import { useToast } from "@/components/providers/ToastProvider";
import { Avatar } from "@/components/ui/Avatar";
import { getErrorMessage, postsApi, usersApi } from "@/lib/api/client";
import { formatCompactCount, formatRelativeTime } from "@/lib/utils/format";
import { isSafeMediaUrl } from "@/lib/utils/media";
import type { PostDto } from "@/types/api";

interface PostDetailModalProps {
  post: PostDto | null;
  onClose: () => void;
  onOpenComments: (post: PostDto) => void;
  onPostUpdated: (updated: PostDto) => void;
  onPostDeleted: (postId: string) => void;
}

export function PostDetailModal({
  post,
  onClose,
  onOpenComments,
  onPostUpdated,
  onPostDeleted,
}: PostDetailModalProps) {
  const { user } = useAuth();
  const { showToast } = useToast();

  const [mediaFailed, setMediaFailed] = useState(false);
  const [confirmDelete, setConfirmDelete] = useState(false);
  const [isDeleting, setIsDeleting] = useState(false);
  const [isLikePending, setIsLikePending] = useState(false);
  const [isFollowPending, setIsFollowPending] = useState(false);

  useEffect(() => {
    setMediaFailed(false);
    setConfirmDelete(false);
  }, [post?.id]);

  useEffect(() => {
    if (!post) {
      return;
    }
    const handleKey = (e: KeyboardEvent) => {
      if (e.key === "Escape") {
        onClose();
      }
    };
    window.addEventListener("keydown", handleKey);
    return () => window.removeEventListener("keydown", handleKey);
  }, [post, onClose]);

  if (!post) {
    return null;
  }

  const isOwner = user?.id === post.author.id;
  const safeMediaUrl = isSafeMediaUrl(post.mediaUrl) ? post.mediaUrl : null;
  const safePosterUrl = isSafeMediaUrl(post.thumbnailUrl) ? post.thumbnailUrl : undefined;
  const safeAudioUrl = isSafeMediaUrl(post.audioUrl) ? post.audioUrl : null;

  const handleToggleLike = async () => {
    if (!user) {
      showToast("Beğenmek için giriş yapmalısın.", "info");
      return;
    }
    if (isLikePending) {
      return;
    }

    const previous = post;
    const optimisticLiked = !post.stats.isLikedByMe;
    const optimisticCount = Math.max(
      0,
      post.stats.likeCount + (optimisticLiked ? 1 : -1),
    );

    onPostUpdated({
      ...post,
      stats: {
        ...post.stats,
        isLikedByMe: optimisticLiked,
        likeCount: optimisticCount,
      },
    });

    setIsLikePending(true);
    try {
      const result = optimisticLiked
        ? await postsApi.like(post.id)
        : await postsApi.unlike(post.id);

      onPostUpdated({
        ...post,
        stats: {
          ...post.stats,
          isLikedByMe: result.isLiked,
          likeCount: result.likeCount,
        },
      });
    } catch (err: unknown) {
      onPostUpdated(previous);
      showToast(getErrorMessage(err, "Beğeni güncellenemedi."), "danger");
    } finally {
      setIsLikePending(false);
    }
  };

  const handleToggleFollow = async () => {
    if (!user) {
      showToast("Takip etmek için giriş yapmalısın.", "info");
      return;
    }
    if (isOwner || isFollowPending) {
      return;
    }

    const previous = post;
    const targetFollowing = !post.author.isFollowingByMe;
    onPostUpdated({
      ...post,
      author: {
        ...post.author,
        isFollowingByMe: targetFollowing,
      },
    });

    setIsFollowPending(true);
    try {
      const status = targetFollowing
        ? await usersApi.follow(post.author.id)
        : await usersApi.unfollow(post.author.id);

      onPostUpdated({
        ...post,
        author: {
          ...post.author,
          isFollowingByMe: status.isFollowing,
        },
      });
    } catch (err: unknown) {
      onPostUpdated(previous);
      showToast(getErrorMessage(err, "Takip durumu güncellenemedi."), "danger");
    } finally {
      setIsFollowPending(false);
    }
  };

  const handleShare = async () => {
    const shareUrl = `${window.location.origin}/?post=${encodeURIComponent(post.id)}`;
    try {
      await navigator.clipboard.writeText(shareUrl);
      showToast("Gönderi bağlantısı kopyalandı.", "success");
    } catch (err: unknown) {
      console.warn("Clipboard write failed:", err);
      showToast("Bağlantı kopyalanamadı.", "warning");
    }
  };

  const handleDelete = async () => {
    setIsDeleting(true);
    try {
      await postsApi.remove(post.id);
      showToast("Gönderi silindi.", "info");
      onPostDeleted(post.id);
      onClose();
    } catch (err: unknown) {
      showToast(getErrorMessage(err, "Gönderi silinemedi."), "danger");
    } finally {
      setIsDeleting(false);
    }
  };

  return (
    <>
      <div className="rl-backdrop" onClick={onClose} aria-hidden="true" />
      <div
        className="rl-modal-dialog-wrap"
        role="dialog"
        aria-modal="true"
        aria-label="Gönderi detayı"
      >
        <div className="rl-modal-panel rl-modal-panel-wide">
          {/* Üst Yazar Başlığı */}
          <header className="d-flex align-items-center justify-content-between gap-2 px-3 py-2 border-bottom border-secondary-subtle">
            <div className="d-flex align-items-center gap-2 min-w-0">
              <Link
                href={`/profile/${encodeURIComponent(post.author.userName)}`}
                onClick={onClose}
                className="d-flex align-items-center gap-2 text-decoration-none min-w-0"
              >
                <Avatar
                  src={post.author.avatarUrl}
                  displayName={post.author.displayName}
                  userName={post.author.userName}
                  size="sm"
                />
                <div className="min-w-0">
                  <div className="fw-semibold small text-truncate">
                    {post.author.displayName}
                  </div>
                  <div className="text-secondary small text-truncate">
                    @{post.author.userName} · {formatRelativeTime(post.createdAt)}
                  </div>
                </div>
              </Link>

              {!isOwner ? (
                <button
                  type="button"
                  className={`btn btn-sm rl-btn-touch ms-2 ${
                    post.author.isFollowingByMe ? "btn-outline-secondary" : "rl-btn-accent"
                  }`}
                  onClick={() => void handleToggleFollow()}
                  disabled={isFollowPending}
                >
                  {post.author.isFollowingByMe ? "Takip Ediliyor" : "Takip Et"}
                </button>
              ) : null}
            </div>

            <button
              type="button"
              className="rl-icon-btn text-secondary"
              onClick={onClose}
              aria-label="Gönderi detayını kapat"
            >
              <i className="bi bi-x-lg" aria-hidden="true" />
            </button>
          </header>

          {/* Medya Gösterimi */}
          <div className="rl-post-modal-media d-flex align-items-center justify-content-center position-relative">
            {safeMediaUrl && !mediaFailed ? (
              post.mediaType === "ReelsVideo" ? (
                <video
                  src={safeMediaUrl}
                  poster={safePosterUrl}
                  controls
                  autoPlay
                  playsInline
                  loop
                  onError={() => setMediaFailed(true)}
                />
              ) : (
                <img
                  src={safeMediaUrl}
                  alt={post.caption ?? `@${post.author.userName} fotoğrafı`}
                  onError={() => setMediaFailed(true)}
                />
              )
            ) : (
              <div className="text-center p-5 text-secondary">
                <i
                  className={`bi ${
                    post.mediaType === "ReelsVideo" ? "bi-film" : "bi-image"
                  } rl-media-fallback-icon d-block mb-2`}
                  aria-hidden="true"
                />
                <p className="small mb-0">Medya önizlemesi yüklenemedi.</p>
              </div>
            )}
          </div>

          {safeAudioUrl && post.mediaType === "Photo" ? (
            <div className="px-3 pt-3 pb-2 border-top border-secondary-subtle rl-surface-elevated">
              <div className="d-flex align-items-center gap-2 mb-2">
                <span className="rl-music-badge badge rounded-pill d-inline-flex align-items-center gap-1">
                  <i className="bi bi-music-note-beamed" aria-hidden="true" />
                  <span>Arka Plan Müziği</span>
                </span>
              </div>
              <audio
                key={safeAudioUrl}
                controls
                autoPlay
                loop
                src={safeAudioUrl}
                className="w-100"
                preload="metadata"
              />
            </div>
          ) : safeAudioUrl ? (
            <div className="px-3 pt-2">
              <span className="rl-music-badge badge rounded-pill d-inline-flex align-items-center gap-1">
                <i className="bi bi-music-note-beamed" aria-hidden="true" />
                <span>Arka Plan Müziği</span>
              </span>
            </div>
          ) : null}

          {/* Alt Etkileşim & Açıklama */}
          <div className="p-3 d-flex flex-column gap-2">
            <div className="d-flex align-items-center justify-content-between flex-wrap gap-2">
              <div className="d-flex align-items-center gap-2">
                <button
                  type="button"
                  className={`rl-icon-btn px-3 gap-1 ${
                    post.stats.isLikedByMe ? "text-danger" : ""
                  }`}
                  onClick={() => void handleToggleLike()}
                  disabled={isLikePending}
                  aria-label={post.stats.isLikedByMe ? "Beğeniyi geri al" : "Gönderiyi beğen"}
                >
                  <i
                    className={`bi ${
                      post.stats.isLikedByMe ? "bi-heart-fill" : "bi-heart"
                    } fs-5`}
                    aria-hidden="true"
                  />
                  <span className="small fw-semibold">
                    {formatCompactCount(post.stats.likeCount)}
                  </span>
                </button>

                <button
                  type="button"
                  className="rl-icon-btn px-3 gap-1"
                  onClick={() => onOpenComments(post)}
                  aria-label="Yorumları aç"
                >
                  <i className="bi bi-chat-dots fs-5" aria-hidden="true" />
                  <span className="small fw-semibold">
                    {formatCompactCount(post.stats.commentCount)}
                  </span>
                </button>

                <button
                  type="button"
                  className="rl-icon-btn"
                  onClick={() => void handleShare()}
                  aria-label="Gönderi bağlantısını paylaş"
                >
                  <i className="bi bi-share fs-5" aria-hidden="true" />
                </button>
              </div>

              {isOwner ? (
                confirmDelete ? (
                  <div className="d-flex align-items-center gap-2">
                    <span className="small text-warning">Silinsin mi?</span>
                    <button
                      type="button"
                      className="btn btn-danger btn-sm rl-btn-touch"
                      onClick={() => void handleDelete()}
                      disabled={isDeleting}
                    >
                      {isDeleting ? "Siliniyor..." : "Evet, Sil"}
                    </button>
                    <button
                      type="button"
                      className="btn btn-outline-secondary btn-sm rl-btn-touch"
                      onClick={() => setConfirmDelete(false)}
                      disabled={isDeleting}
                    >
                      İptal
                    </button>
                  </div>
                ) : (
                  <button
                    type="button"
                    className="rl-icon-btn text-danger"
                    onClick={() => setConfirmDelete(true)}
                    aria-label="Gönderiyi sil"
                  >
                    <i className="bi bi-trash3 fs-5" aria-hidden="true" />
                  </button>
                )
              ) : null}
            </div>

            {post.caption ? (
              <p className="mb-0 small text-break">{post.caption}</p>
            ) : null}
          </div>
        </div>
      </div>
    </>
  );
}
