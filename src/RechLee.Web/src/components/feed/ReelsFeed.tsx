"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { useCallback, useEffect, useRef, useState } from "react";
import { CommentDrawer } from "@/components/comments/CommentDrawer";
import { ReelsCard } from "@/components/feed/ReelsCard";
import { useAuth } from "@/components/providers/AuthProvider";
import { useToast } from "@/components/providers/ToastProvider";
import { getErrorMessage, postsApi, usersApi } from "@/lib/api/client";
import type { FeedType, PostDto } from "@/types/api";

export function ReelsFeed() {
  const searchParams = useSearchParams();
  const sharedPostId = searchParams.get("post");

  const { user, isLoading: isAuthLoading } = useAuth();
  const { showToast } = useToast();

  const [feedType, setFeedType] = useState<FeedType>("Explore");
  const [posts, setPosts] = useState<PostDto[]>([]);
  const [nextCursor, setNextCursor] = useState<string | null>(null);
  const [hasMore, setHasMore] = useState(false);

  const [isLoading, setIsLoading] = useState(true);
  const [isLoadingMore, setIsLoadingMore] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const [activeIndex, setActiveIndex] = useState(0);
  const [isMuted, setIsMuted] = useState(true);

  const [commentPost, setCommentPost] = useState<PostDto | null>(null);
  const [postToDelete, setPostToDelete] = useState<PostDto | null>(null);
  const [isDeletingPost, setIsDeletingPost] = useState(false);

  const viewportRef = useRef<HTMLDivElement | null>(null);
  const slideRefs = useRef<Map<number, HTMLElement>>(new Map());
  const pendingLikeIdsRef = useRef<Set<string>>(new Set());
  const pendingFollowIdsRef = useRef<Set<string>>(new Set());

  const loadFeed = useCallback(
    async (targetFeed: FeedType) => {
      if (targetFeed === "Following" && !isAuthLoading && !user) {
        setPosts([]);
        setNextCursor(null);
        setHasMore(false);
        setErrorMessage(null);
        setIsLoading(false);
        return;
      }

      setIsLoading(true);
      setErrorMessage(null);

      try {
        const page = await postsApi.getFeed({
          feed: targetFeed,
          limit: 15,
        });

        let mergedItems = page.items;

        if (sharedPostId && targetFeed === "Explore") {
          const existsInPage = page.items.some((item) => item.id === sharedPostId);
          if (!existsInPage) {
            try {
              const targetPost = await postsApi.getById(sharedPostId);
              mergedItems = [targetPost, ...page.items];
            } catch (err: unknown) {
              console.warn("Shared post could not be loaded:", err);
            }
          } else {
            const matched = page.items.find((item) => item.id === sharedPostId);
            if (matched) {
              mergedItems = [
                matched,
                ...page.items.filter((item) => item.id !== sharedPostId),
              ];
            }
          }
        }

        setPosts(mergedItems);
        setNextCursor(page.nextCursor);
        setHasMore(page.hasMore);
        setActiveIndex(0);
        if (viewportRef.current) {
          viewportRef.current.scrollTop = 0;
        }
      } catch (err: unknown) {
        setErrorMessage(getErrorMessage(err, "Akış yüklenemedi."));
      } finally {
        setIsLoading(false);
      }
    },
    [isAuthLoading, sharedPostId, user],
  );

  useEffect(() => {
    if (feedType === "Following" && isAuthLoading) {
      return;
    }
    void loadFeed(feedType);
  }, [feedType, isAuthLoading, loadFeed]);

  const loadMore = useCallback(async () => {
    if (!hasMore || !nextCursor || isLoadingMore) {
      return;
    }

    setIsLoadingMore(true);
    try {
      const page = await postsApi.getFeed({
        feed: feedType,
        cursor: nextCursor,
        limit: 15,
      });

      setPosts((prev) => {
        const existingIds = new Set(prev.map((item) => item.id));
        const uniqueNew = page.items.filter((item) => !existingIds.has(item.id));
        return [...prev, ...uniqueNew];
      });
      setNextCursor(page.nextCursor);
      setHasMore(page.hasMore);
    } catch (err: unknown) {
      showToast(getErrorMessage(err, "Daha fazla gönderi yüklenemedi."), "danger");
    } finally {
      setIsLoadingMore(false);
    }
  }, [feedType, hasMore, isLoadingMore, nextCursor, showToast]);

  // IntersectionObserver ile yalnızca %75+ görünür olan tek videoyu aktif et
  useEffect(() => {
    const viewport = viewportRef.current;
    if (!viewport || posts.length === 0) {
      return;
    }

    const observer = new IntersectionObserver(
      (entries) => {
        let bestIndex: number | null = null;
        let bestRatio = 0;

        for (const entry of entries) {
          if (entry.isIntersecting && entry.intersectionRatio >= 0.75) {
            const rawIndex = entry.target.getAttribute("data-slide-index");
            const parsedIndex = rawIndex ? Number.parseInt(rawIndex, 10) : Number.NaN;
            if (!Number.isNaN(parsedIndex) && entry.intersectionRatio >= bestRatio) {
              bestRatio = entry.intersectionRatio;
              bestIndex = parsedIndex;
            }
          }
        }

        if (bestIndex !== null) {
          setActiveIndex(bestIndex);
        }
      },
      {
        root: viewport,
        threshold: [0.75, 0.9],
      },
    );

    for (const element of slideRefs.current.values()) {
      observer.observe(element);
    }

    return () => {
      observer.disconnect();
    };
  }, [posts.length]);

  useEffect(() => {
    if (posts.length > 0 && activeIndex >= posts.length - 3 && hasMore) {
      void loadMore();
    }
  }, [activeIndex, hasMore, loadMore, posts.length]);

  const scrollToSlide = useCallback((index: number) => {
    const target = slideRefs.current.get(index);
    if (target) {
      target.scrollIntoView({ behavior: "smooth", block: "start" });
    }
  }, []);

  useEffect(() => {
    const handleKeyDown = (event: KeyboardEvent) => {
      if (commentPost || postToDelete) {
        return;
      }
      const tag = (event.target as HTMLElement | null)?.tagName;
      if (tag === "INPUT" || tag === "TEXTAREA") {
        return;
      }

      if (event.key === "ArrowDown" && activeIndex < posts.length - 1) {
        event.preventDefault();
        scrollToSlide(activeIndex + 1);
      } else if (event.key === "ArrowUp" && activeIndex > 0) {
        event.preventDefault();
        scrollToSlide(activeIndex - 1);
      }
    };

    window.addEventListener("keydown", handleKeyDown);
    return () => window.removeEventListener("keydown", handleKeyDown);
  }, [activeIndex, commentPost, postToDelete, posts.length, scrollToSlide]);

  const handleToggleLike = useCallback(
    async (post: PostDto) => {
      if (!user) {
        showToast("Beğenmek için giriş yapmalısın.", "info");
        return;
      }
      if (pendingLikeIdsRef.current.has(post.id)) {
        return;
      }

      pendingLikeIdsRef.current.add(post.id);
      const previousLiked = post.stats.isLikedByMe;
      const previousCount = post.stats.likeCount;
      const nextLiked = !previousLiked;
      const nextCount = Math.max(0, previousCount + (nextLiked ? 1 : -1));

      setPosts((prev) =>
        prev.map((item) =>
          item.id === post.id
            ? {
                ...item,
                stats: {
                  ...item.stats,
                  isLikedByMe: nextLiked,
                  likeCount: nextCount,
                },
              }
            : item,
        ),
      );

      try {
        const result = nextLiked
          ? await postsApi.like(post.id)
          : await postsApi.unlike(post.id);

        setPosts((prev) =>
          prev.map((item) =>
            item.id === post.id
              ? {
                  ...item,
                  stats: {
                    ...item.stats,
                    isLikedByMe: result.isLiked,
                    likeCount: result.likeCount,
                  },
                }
              : item,
          ),
        );
      } catch (err: unknown) {
        setPosts((prev) =>
          prev.map((item) =>
            item.id === post.id
              ? {
                  ...item,
                  stats: {
                    ...item.stats,
                    isLikedByMe: previousLiked,
                    likeCount: previousCount,
                  },
                }
              : item,
          ),
        );
        showToast(getErrorMessage(err, "Beğeni güncellenemedi."), "danger");
      } finally {
        pendingLikeIdsRef.current.delete(post.id);
      }
    },
    [showToast, user],
  );

  const handleFollowAuthor = useCallback(
    async (post: PostDto) => {
      if (!user) {
        showToast("Takip etmek için giriş yapmalısın.", "info");
        return;
      }

      const authorId = post.author.id;
      if (authorId === user.id || pendingFollowIdsRef.current.has(authorId)) {
        return;
      }

      pendingFollowIdsRef.current.add(authorId);
      const previousFollowing = post.author.isFollowingByMe;
      const nextFollowing = !previousFollowing;

      setPosts((prev) =>
        prev.map((item) =>
          item.author.id === authorId
            ? {
                ...item,
                author: { ...item.author, isFollowingByMe: nextFollowing },
              }
            : item,
        ),
      );

      try {
        const status = nextFollowing
          ? await usersApi.follow(authorId)
          : await usersApi.unfollow(authorId);

        setPosts((prev) =>
          prev.map((item) =>
            item.author.id === authorId
              ? {
                  ...item,
                  author: { ...item.author, isFollowingByMe: status.isFollowing },
                }
              : item,
          ),
        );
        if (status.isFollowing) {
          showToast(`@${post.author.userName} takip edildi.`, "success");
        }
      } catch (err: unknown) {
        setPosts((prev) =>
          prev.map((item) =>
            item.author.id === authorId
              ? {
                  ...item,
                  author: { ...item.author, isFollowingByMe: previousFollowing },
                }
              : item,
          ),
        );
        showToast(getErrorMessage(err, "Takip işlemi tamamlanamadı."), "danger");
      } finally {
        pendingFollowIdsRef.current.delete(authorId);
      }
    },
    [showToast, user],
  );

  const handleShare = useCallback(
    async (post: PostDto) => {
      const shareUrl = `${window.location.origin}/?post=${encodeURIComponent(post.id)}`;
      try {
        await navigator.clipboard.writeText(shareUrl);
        showToast("Bağlantı kopyalandı.", "success");
      } catch (err: unknown) {
        console.warn("Clipboard API error:", err);
        showToast("Bağlantı panoya kopyalanamadı.", "warning");
      }
    },
    [showToast],
  );

  const handleConfirmDeletePost = async () => {
    if (!postToDelete) {
      return;
    }

    setIsDeletingPost(true);
    try {
      await postsApi.remove(postToDelete.id);
      setPosts((prev) => prev.filter((item) => item.id !== postToDelete.id));
      setPostToDelete(null);
      showToast("Gönderi silindi.", "info");
    } catch (err: unknown) {
      showToast(getErrorMessage(err, "Gönderi silinemedi."), "danger");
    } finally {
      setIsDeletingPost(false);
    }
  };

  const handleCommentCountDelta = useCallback((postId: string, delta: number) => {
    setPosts((prev) =>
      prev.map((item) =>
        item.id === postId
          ? {
              ...item,
              stats: {
                ...item.stats,
                commentCount: Math.max(0, item.stats.commentCount + delta),
              },
            }
          : item,
      ),
    );
  }, []);

  const handleForceMute = useCallback(() => {
    setIsMuted(true);
  }, []);

  const registerSlideRef = useCallback(
    (index: number) => (element: HTMLElement | null) => {
      if (element) {
        slideRefs.current.set(index, element);
      } else {
        slideRefs.current.delete(index);
      }
    },
    [],
  );

  const showFollowingLoginPrompt =
    feedType === "Following" && !isAuthLoading && !user;

  return (
    <div className="rl-reels-page">
      {/* Üst Keşfet / Takip Edilenler Sekmeleri */}
      <header className="rl-feed-topbar">
        <div className="rl-feed-topbar-inner d-flex align-items-center justify-content-center gap-2">
          <button
            type="button"
            className={`rl-feed-tab ${feedType === "Explore" ? "rl-feed-tab-active" : ""}`}
            onClick={() => setFeedType("Explore")}
          >
            Keşfet
          </button>
          <button
            type="button"
            className={`rl-feed-tab ${feedType === "Following" ? "rl-feed-tab-active" : ""}`}
            onClick={() => setFeedType("Following")}
          >
            Takip Edilenler
          </button>
        </div>
      </header>

      {/* Durum & Akış Görünümü */}
      {isLoading ? (
        <div className="rl-reels-slide px-3">
          <div className="rl-reels-stage d-flex flex-column justify-content-end p-4">
            <div className="rl-skeleton rl-skeleton-line-md w-50 mb-2" />
            <div className="rl-skeleton rl-skeleton-line-sm w-75 mb-4" />
          </div>
        </div>
      ) : showFollowingLoginPrompt ? (
        <div className="rl-reels-slide px-3">
          <div className="rl-card p-4 text-center rl-auth-card">
            <i
              className="bi bi-people-fill fs-1 text-info d-block mb-3"
              aria-hidden="true"
            />
            <h1 className="h5 fw-bold mb-2">Takip Edilenler Akışı</h1>
            <p className="text-secondary small mb-4">
              Takip ettiğin içerik üreticilerinin dikey Reels videolarını ve
              fotoğraflarını görmek için oturum açmalısın.
            </p>
            <div className="d-flex gap-2 justify-content-center">
              <Link
                href="/login?next=/"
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
        </div>
      ) : errorMessage ? (
        <div className="rl-reels-slide px-3">
          <div className="rl-card p-4 text-center rl-auth-card">
            <i
              className="bi bi-wifi-off fs-1 text-danger d-block mb-3"
              aria-hidden="true"
            />
            <h1 className="h5 fw-bold mb-2">Akış Yüklenemedi</h1>
            <p className="text-secondary small mb-4">{errorMessage}</p>
            <button
              type="button"
              className="btn rl-btn-accent px-4"
              onClick={() => void loadFeed(feedType)}
            >
              Tekrar Dene
            </button>
          </div>
        </div>
      ) : posts.length === 0 ? (
        <div className="rl-reels-slide px-3">
          <div className="rl-card p-4 text-center rl-auth-card">
            <i
              className="bi bi-camera-reels fs-1 text-secondary d-block mb-3"
              aria-hidden="true"
            />
            <h1 className="h5 fw-bold mb-2">
              {feedType === "Following"
                ? "Takip akışın henüz boş"
                : "Henüz gönderi paylaşılmamış"}
            </h1>
            <p className="text-secondary small mb-4">
              {feedType === "Following"
                ? "Keşfet sekmesinden yeni içerik üreticilerini takip edebilirsin."
                : "İlk dikey Reels videosunu veya fotoğrafını sen paylaş."}
            </p>
            <div className="d-flex gap-2 justify-content-center flex-wrap">
              {feedType === "Following" ? (
                <button
                  type="button"
                  className="btn rl-btn-accent px-4"
                  onClick={() => setFeedType("Explore")}
                >
                  Keşfet&apos;e Dön
                </button>
              ) : (
                <Link
                  href="/create"
                  className="btn rl-btn-accent px-4 d-inline-flex align-items-center"
                >
                  İçerik Paylaş
                </Link>
              )}
            </div>
          </div>
        </div>
      ) : (
        <div ref={viewportRef} className="rl-reels-viewport">
          {posts.map((post, index) => (
            <section
              key={post.id}
              ref={registerSlideRef(index)}
              data-slide-index={index}
              className="rl-reels-slide"
              aria-label={`@${post.author.userName} gönderisi`}
            >
              <ReelsCard
                post={post}
                index={index}
                isActive={index === activeIndex}
                shouldMountVideo={Math.abs(index - activeIndex) <= 1}
                isMuted={isMuted}
                currentUserId={user?.id ?? null}
                onToggleMute={() => setIsMuted((prev) => !prev)}
                onForceMute={handleForceMute}
                onToggleLike={(target) => void handleToggleLike(target)}
                onFollowAuthor={(target) => void handleFollowAuthor(target)}
                onOpenComments={(target) => setCommentPost(target)}
                onShare={(target) => void handleShare(target)}
                onRequestDelete={(target) => setPostToDelete(target)}
              />
            </section>
          ))}

          {hasMore ? (
            <div className="d-flex justify-content-center py-4">
              <button
                type="button"
                className="btn btn-outline-light btn-sm rl-btn-touch"
                onClick={() => void loadMore()}
                disabled={isLoadingMore}
              >
                {isLoadingMore ? "Yükleniyor..." : "Daha Fazla Yükle"}
              </button>
            </div>
          ) : null}
        </div>
      )}

      {/* Masaüstü Hızlı Yukarı / Aşağı Kaydırma Okları */}
      {posts.length > 1 && !isLoading ? (
        <div className="d-none d-lg-flex flex-column gap-2 position-fixed end-0 top-50 translate-middle-y me-3 z-3">
          <button
            type="button"
            className="rl-rail-btn"
            onClick={() => scrollToSlide(Math.max(0, activeIndex - 1))}
            disabled={activeIndex === 0}
            aria-label="Önceki gönderi"
          >
            <i className="bi bi-chevron-up" aria-hidden="true" />
          </button>
          <button
            type="button"
            className="rl-rail-btn"
            onClick={() =>
              scrollToSlide(Math.min(posts.length - 1, activeIndex + 1))
            }
            disabled={activeIndex >= posts.length - 1}
            aria-label="Sonraki gönderi"
          >
            <i className="bi bi-chevron-down" aria-hidden="true" />
          </button>
        </div>
      ) : null}

      {/* Yorum Çekmecesi */}
      <CommentDrawer
        postId={commentPost?.id ?? null}
        postAuthorId={commentPost?.author.id ?? null}
        isOpen={commentPost !== null}
        onClose={() => setCommentPost(null)}
        onCommentCountDelta={handleCommentCountDelta}
      />

      {/* Gönderi Silme Onay Modalı */}
      {postToDelete ? (
        <>
          <div
            className="rl-backdrop"
            onClick={() => (!isDeletingPost ? setPostToDelete(null) : undefined)}
            aria-hidden="true"
          />
          <div
            className="rl-modal-dialog-wrap"
            role="dialog"
            aria-modal="true"
            aria-label="Gönderiyi silme onayı"
          >
            <div className="rl-modal-panel p-4">
              <h2 className="h5 fw-bold mb-2">Gönderiyi Sil</h2>
              <p className="text-secondary small mb-4">
                Bu gönderiyi kalıcı olarak kaldırmak istediğine emin misin? Bu işlem
                geri alınamaz.
              </p>
              <div className="d-flex justify-content-end gap-2">
                <button
                  type="button"
                  className="btn btn-outline-secondary rl-btn-touch"
                  onClick={() => setPostToDelete(null)}
                  disabled={isDeletingPost}
                >
                  İptal
                </button>
                <button
                  type="button"
                  className="btn btn-danger rl-btn-touch"
                  onClick={() => void handleConfirmDeletePost()}
                  disabled={isDeletingPost}
                >
                  {isDeletingPost ? "Siliniyor..." : "Evet, Sil"}
                </button>
              </div>
            </div>
          </div>
        </>
      ) : null}
    </div>
  );
}
