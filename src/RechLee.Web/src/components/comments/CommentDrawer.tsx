"use client";

import Link from "next/link";
import { useCallback, useEffect, useRef, useState, type FormEvent } from "react";
import { useAuth } from "@/components/providers/AuthProvider";
import { useToast } from "@/components/providers/ToastProvider";
import { Avatar } from "@/components/ui/Avatar";
import {
  ApiError,
  commentsApi,
  getErrorMessage,
  getFieldError,
} from "@/lib/api/client";
import { formatRelativeTime } from "@/lib/utils/format";
import type { CommentDto, CommentReplyDto } from "@/types/api";

interface CommentDrawerProps {
  postId: string | null;
  postAuthorId: string | null;
  isOpen: boolean;
  onClose: () => void;
  onCommentCountDelta: (postId: string, delta: number) => void;
}

interface ReplyTarget {
  commentId: string;
  userName: string;
}

export function CommentDrawer({
  postId,
  postAuthorId,
  isOpen,
  onClose,
  onCommentCountDelta,
}: CommentDrawerProps) {
  const { user } = useAuth();
  const { showToast } = useToast();

  const [comments, setComments] = useState<CommentDto[]>([]);
  const [nextCursor, setNextCursor] = useState<string | null>(null);
  const [hasMore, setHasMore] = useState(false);
  const [isLoading, setIsLoading] = useState(false);
  const [isLoadingMore, setIsLoadingMore] = useState(false);
  const [loadError, setLoadError] = useState<string | null>(null);

  const [content, setContent] = useState("");
  const [replyTarget, setReplyTarget] = useState<ReplyTarget | null>(null);
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [submitError, setSubmitError] = useState<string | null>(null);
  const [deletingIds, setDeletingIds] = useState<Set<string>>(new Set());
  const [collapsedParentIds, setCollapsedParentIds] = useState<Set<string>>(new Set());

  const inputRef = useRef<HTMLInputElement | null>(null);

  const loadComments = useCallback(async (targetPostId: string) => {
    setIsLoading(true);
    setLoadError(null);
    try {
      const page = await commentsApi.list(targetPostId, null, 20);
      setComments(page.items);
      setNextCursor(page.nextCursor);
      setHasMore(page.hasMore);
    } catch (err: unknown) {
      setLoadError(getErrorMessage(err, "Yorumlar yüklenemedi."));
    } finally {
      setIsLoading(false);
    }
  }, []);

  useEffect(() => {
    if (!isOpen || !postId) {
      return;
    }

    setComments([]);
    setNextCursor(null);
    setHasMore(false);
    setReplyTarget(null);
    setContent("");
    setSubmitError(null);
    setCollapsedParentIds(new Set());
    void loadComments(postId);
  }, [isOpen, postId, loadComments]);

  useEffect(() => {
    if (!isOpen) {
      return;
    }
    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === "Escape") {
        onClose();
      }
    };
    window.addEventListener("keydown", handleKeyDown);
    return () => window.removeEventListener("keydown", handleKeyDown);
  }, [isOpen, onClose]);

  if (!isOpen || !postId) {
    return null;
  }

  const handleLoadMore = async () => {
    if (!nextCursor || isLoadingMore) {
      return;
    }
    setIsLoadingMore(true);
    try {
      const page = await commentsApi.list(postId, nextCursor, 20);
      setComments((prev) => {
        const existingIds = new Set(prev.map((item) => item.id));
        const uniqueNew = page.items.filter((item) => !existingIds.has(item.id));
        return [...prev, ...uniqueNew];
      });
      setNextCursor(page.nextCursor);
      setHasMore(page.hasMore);
    } catch (err: unknown) {
      showToast(getErrorMessage(err, "Daha fazla yorum yüklenemedi."), "danger");
    } finally {
      setIsLoadingMore(false);
    }
  };

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const trimmed = content.trim();
    if (!trimmed) {
      setSubmitError("Yorum içeriği boş olamaz.");
      return;
    }

    setIsSubmitting(true);
    setSubmitError(null);

    try {
      const created = await commentsApi.create(postId, {
        content: trimmed,
        parentCommentId: replyTarget?.commentId ?? null,
      });

      if (replyTarget) {
        const replyItem: CommentReplyDto = {
          id: created.id,
          postId: created.postId,
          parentCommentId: replyTarget.commentId,
          content: created.content,
          createdAt: created.createdAt,
          author: created.author,
        };

        setComments((prev) =>
          prev.map((comment) =>
            comment.id === replyTarget.commentId
              ? { ...comment, replies: [...comment.replies, replyItem] }
              : comment,
          ),
        );
        setCollapsedParentIds((prev) => {
          const next = new Set(prev);
          next.delete(replyTarget.commentId);
          return next;
        });
      } else {
        setComments((prev) => [...prev, created]);
      }

      onCommentCountDelta(postId, 1);
      setContent("");
      setReplyTarget(null);
    } catch (err: unknown) {
      if (err instanceof ApiError) {
        const fieldMsg = getFieldError(err.problem.errors, "Content");
        setSubmitError(fieldMsg ?? err.problem.detail ?? err.message);
      } else {
        setSubmitError(getErrorMessage(err, "Yorum gönderilemedi."));
      }
    } finally {
      setIsSubmitting(false);
    }
  };

  const handleDeleteRootComment = async (comment: CommentDto) => {
    if (deletingIds.has(comment.id)) {
      return;
    }

    setDeletingIds((prev) => new Set(prev).add(comment.id));
    try {
      await commentsApi.remove(comment.id);
      const removedCount = 1 + comment.replies.length;
      setComments((prev) => prev.filter((item) => item.id !== comment.id));
      onCommentCountDelta(postId, -removedCount);
      if (replyTarget?.commentId === comment.id) {
        setReplyTarget(null);
      }
      showToast("Yorum silindi.", "info");
    } catch (err: unknown) {
      showToast(getErrorMessage(err, "Yorum silinemedi."), "danger");
    } finally {
      setDeletingIds((prev) => {
        const next = new Set(prev);
        next.delete(comment.id);
        return next;
      });
    }
  };

  const handleDeleteReply = async (reply: CommentReplyDto) => {
    if (deletingIds.has(reply.id)) {
      return;
    }

    setDeletingIds((prev) => new Set(prev).add(reply.id));
    try {
      await commentsApi.remove(reply.id);
      setComments((prev) =>
        prev.map((comment) =>
          comment.id === reply.parentCommentId
            ? {
                ...comment,
                replies: comment.replies.filter((item) => item.id !== reply.id),
              }
            : comment,
        ),
      );
      onCommentCountDelta(postId, -1);
      showToast("Yanıt silindi.", "info");
    } catch (err: unknown) {
      showToast(getErrorMessage(err, "Yanıt silinemedi."), "danger");
    } finally {
      setDeletingIds((prev) => {
        const next = new Set(prev);
        next.delete(reply.id);
        return next;
      });
    }
  };

  const toggleReplies = (commentId: string) => {
    setCollapsedParentIds((prev) => {
      const next = new Set(prev);
      if (next.has(commentId)) {
        next.delete(commentId);
      } else {
        next.add(commentId);
      }
      return next;
    });
  };

  const canDelete = (authorId: string): boolean => {
    if (!user) {
      return false;
    }
    return user.id === authorId || (postAuthorId !== null && user.id === postAuthorId);
  };

  return (
    <>
      <div className="rl-backdrop" onClick={onClose} aria-hidden="true" />
      <section
        className="rl-comment-drawer"
        role="dialog"
        aria-modal="true"
        aria-label="Yorumlar"
      >
        {/* Çekmece Başlığı */}
        <header className="d-flex align-items-center justify-content-between px-3 py-2 border-bottom border-secondary-subtle">
          <h2 className="h6 mb-0 fw-bold">Yorumlar</h2>
          <button
            type="button"
            className="rl-icon-btn text-secondary"
            onClick={onClose}
            aria-label="Yorum çekmecesini kapat"
          >
            <i className="bi bi-x-lg" aria-hidden="true" />
          </button>
        </header>

        {/* Yorum Listesi */}
        <div className="flex-grow-1 rl-scroll-area p-3">
          {isLoading ? (
            <div className="d-flex flex-column gap-3">
              {[1, 2, 3].map((item) => (
                <div key={item} className="d-flex gap-2 align-items-start">
                  <div className="rl-skeleton rl-skeleton-avatar" />
                  <div className="flex-grow-1 d-flex flex-column gap-2">
                    <div className="rl-skeleton rl-skeleton-line-sm w-50" />
                    <div className="rl-skeleton rl-skeleton-line-md w-100" />
                  </div>
                </div>
              ))}
            </div>
          ) : loadError ? (
            <div className="text-center py-4">
              <p className="text-danger small mb-3">{loadError}</p>
              <button
                type="button"
                className="btn btn-outline-light btn-sm rl-btn-touch"
                onClick={() => void loadComments(postId)}
              >
                Tekrar Dene
              </button>
            </div>
          ) : comments.length === 0 ? (
            <div className="text-center py-5 text-secondary">
              <i className="bi bi-chat-square-text fs-1 d-block mb-2" aria-hidden="true" />
              <p className="mb-1 fw-semibold text-light">Henüz yorum yok</p>
              <p className="small mb-0">İlk yorumu paylaşarak sohbeti başlat.</p>
            </div>
          ) : (
            <div className="d-flex flex-column gap-3">
              {comments.map((comment) => {
                const isCollapsed = collapsedParentIds.has(comment.id);
                const isDeletingRoot = deletingIds.has(comment.id);

                return (
                  <article key={comment.id} className="d-flex flex-column gap-2">
                    <div className="d-flex gap-2 align-items-start">
                      <Link
                        href={`/profile/${encodeURIComponent(comment.author.userName)}`}
                        onClick={onClose}
                        aria-label={`${comment.author.displayName} profiline git`}
                      >
                        <Avatar
                          src={comment.author.avatarUrl}
                          displayName={comment.author.displayName}
                          userName={comment.author.userName}
                          size="sm"
                        />
                      </Link>

                      <div className="flex-grow-1 min-w-0">
                        <div className="d-flex align-items-center justify-content-between gap-2">
                          <div className="d-flex align-items-center gap-2 min-w-0">
                            <Link
                              href={`/profile/${encodeURIComponent(comment.author.userName)}`}
                              onClick={onClose}
                              className="fw-semibold small text-decoration-none text-truncate"
                            >
                              @{comment.author.userName}
                            </Link>
                            <span className="text-secondary small">
                              {formatRelativeTime(comment.createdAt)}
                            </span>
                          </div>

                          {canDelete(comment.author.id) ? (
                            <button
                              type="button"
                              className="rl-icon-btn text-secondary btn-sm"
                              onClick={() => void handleDeleteRootComment(comment)}
                              disabled={isDeletingRoot}
                              aria-label="Yorumu sil"
                            >
                              <i className="bi bi-trash3" aria-hidden="true" />
                            </button>
                          ) : null}
                        </div>

                        <p className="mb-1 small text-break">{comment.content}</p>

                        <div className="d-flex align-items-center gap-2">
                          {user ? (
                            <button
                              type="button"
                              className="btn btn-link btn-sm text-secondary text-decoration-none p-0 rl-btn-touch d-inline-flex align-items-center"
                              onClick={() => {
                                setReplyTarget({
                                  commentId: comment.id,
                                  userName: comment.author.userName,
                                });
                                inputRef.current?.focus();
                              }}
                            >
                              Yanıtla
                            </button>
                          ) : null}

                          {comment.replies.length > 0 ? (
                            <button
                              type="button"
                              className="btn btn-link btn-sm text-info text-decoration-none p-0 rl-btn-touch d-inline-flex align-items-center"
                              onClick={() => toggleReplies(comment.id)}
                            >
                              {isCollapsed
                                ? `Yanıtları Gör (${comment.replies.length})`
                                : `Yanıtları Gizle (${comment.replies.length})`}
                            </button>
                          ) : null}
                        </div>
                      </div>
                    </div>

                    {/* 1. Seviye Yanıtlar */}
                    {comment.replies.length > 0 && !isCollapsed ? (
                      <div className="ms-4 ps-3 border-start border-secondary-subtle d-flex flex-column gap-2">
                        {comment.replies.map((reply) => {
                          const isDeletingReply = deletingIds.has(reply.id);
                          return (
                            <div
                              key={reply.id}
                              className="d-flex gap-2 align-items-start"
                            >
                              <Link
                                href={`/profile/${encodeURIComponent(reply.author.userName)}`}
                                onClick={onClose}
                                aria-label={`${reply.author.displayName} profiline git`}
                              >
                                <Avatar
                                  src={reply.author.avatarUrl}
                                  displayName={reply.author.displayName}
                                  userName={reply.author.userName}
                                  size="sm"
                                />
                              </Link>

                              <div className="flex-grow-1 min-w-0">
                                <div className="d-flex align-items-center justify-content-between gap-2">
                                  <div className="d-flex align-items-center gap-2 min-w-0">
                                    <Link
                                      href={`/profile/${encodeURIComponent(reply.author.userName)}`}
                                      onClick={onClose}
                                      className="fw-semibold small text-decoration-none text-truncate"
                                    >
                                      @{reply.author.userName}
                                    </Link>
                                    <span className="text-secondary small">
                                      {formatRelativeTime(reply.createdAt)}
                                    </span>
                                  </div>

                                  {canDelete(reply.author.id) ? (
                                    <button
                                      type="button"
                                      className="rl-icon-btn text-secondary btn-sm"
                                      onClick={() => void handleDeleteReply(reply)}
                                      disabled={isDeletingReply}
                                      aria-label="Yanıtı sil"
                                    >
                                      <i className="bi bi-trash3" aria-hidden="true" />
                                    </button>
                                  ) : null}
                                </div>
                                <p className="mb-0 small text-break">{reply.content}</p>
                              </div>
                            </div>
                          );
                        })}
                      </div>
                    ) : null}
                  </article>
                );
              })}

              {hasMore ? (
                <div className="text-center pt-2">
                  <button
                    type="button"
                    className="btn btn-outline-secondary btn-sm rl-btn-touch"
                    onClick={() => void handleLoadMore()}
                    disabled={isLoadingMore}
                  >
                    {isLoadingMore ? "Yükleniyor..." : "Daha Fazla Yorum Yükle"}
                  </button>
                </div>
              ) : null}
            </div>
          )}
        </div>

        {/* Alt Yorum Yazma Alanı */}
        <footer className="p-3 border-top border-secondary-subtle">
          {user ? (
            <form onSubmit={(e) => void handleSubmit(e)} noValidate>
              {replyTarget ? (
                <div className="d-flex align-items-center justify-content-between px-2 py-1 mb-2 rounded-3 rl-surface-elevated small">
                  <span className="text-info text-truncate">
                    @{replyTarget.userName} kullanıcısına yanıt veriliyor
                  </span>
                  <button
                    type="button"
                    className="rl-icon-btn text-secondary"
                    aria-label="Yanıtlamayı iptal et"
                    onClick={() => setReplyTarget(null)}
                  >
                    <i className="bi bi-x" aria-hidden="true" />
                  </button>
                </div>
              ) : null}

              <div className="d-flex align-items-center gap-2">
                <input
                  ref={inputRef}
                  type="text"
                  className={`form-control rl-input ${submitError ? "is-invalid" : ""}`}
                  placeholder={
                    replyTarget ? "Yanıtını yaz..." : "Yorum ekle..."
                  }
                  value={content}
                  onChange={(e) => {
                    setContent(e.target.value);
                    if (submitError) {
                      setSubmitError(null);
                    }
                  }}
                  maxLength={1000}
                  disabled={isSubmitting}
                  aria-label="Yorum metni"
                />
                <button
                  type="submit"
                  className="btn rl-btn-accent px-3 flex-shrink-0"
                  disabled={isSubmitting || content.trim().length === 0}
                  aria-label="Yorumu gönder"
                >
                  {isSubmitting ? (
                    <span className="spinner-border spinner-border-sm" aria-hidden="true" />
                  ) : (
                    <i className="bi bi-send-fill" aria-hidden="true" />
                  )}
                </button>
              </div>
              {submitError ? (
                <div className="invalid-feedback d-block">{submitError}</div>
              ) : null}
            </form>
          ) : (
            <div className="d-flex align-items-center justify-content-between gap-2">
              <span className="small text-secondary">
                Yorum veya yanıt yazmak için giriş yapmalısın.
              </span>
              <Link
                href="/login"
                onClick={onClose}
                className="btn rl-btn-accent btn-sm px-3 d-inline-flex align-items-center"
              >
                Giriş Yap
              </Link>
            </div>
          )}
        </footer>
      </section>
    </>
  );
}
