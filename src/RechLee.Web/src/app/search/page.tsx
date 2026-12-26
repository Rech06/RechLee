"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useCallback, useEffect, useRef, useState, type FormEvent } from "react";
import { CommentDrawer } from "@/components/comments/CommentDrawer";
import { AppShell } from "@/components/layout/AppShell";
import { PostDetailModal } from "@/components/posts/PostDetailModal";
import { PostGrid } from "@/components/posts/PostGrid";
import { useAuth } from "@/components/providers/AuthProvider";
import { useToast } from "@/components/providers/ToastProvider";
import { Avatar } from "@/components/ui/Avatar";
import { getErrorMessage, postsApi, usersApi } from "@/lib/api/client";
import type { PostDto, UserSummaryDto } from "@/types/api";

export const dynamic = "force-dynamic";

type SearchTab = "All" | "Users" | "Posts";

export default function SearchPage() {
  const router = useRouter();
  const { user: currentUser } = useAuth();
  const { showToast } = useToast();

  const [query, setQuery] = useState("");
  const [debouncedQuery, setDebouncedQuery] = useState("");
  const [activeTab, setActiveTab] = useState<SearchTab>("All");

  const [users, setUsers] = useState<UserSummaryDto[]>([]);
  const [usersNextCursor, setUsersNextCursor] = useState<string | null>(null);
  const [usersHasMore, setUsersHasMore] = useState(false);

  const [posts, setPosts] = useState<PostDto[]>([]);
  const [postsNextCursor, setPostsNextCursor] = useState<string | null>(null);
  const [postsHasMore, setPostsHasMore] = useState(false);

  const [isLoading, setIsLoading] = useState(true);
  const [isLoadingMoreUsers, setIsLoadingMoreUsers] = useState(false);
  const [isLoadingMorePosts, setIsLoadingMorePosts] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const [selectedPost, setSelectedPost] = useState<PostDto | null>(null);
  const [commentPost, setCommentPost] = useState<PostDto | null>(null);
  const pendingFollowIdsRef = useRef<Set<string>>(new Set());

  useEffect(() => {
    const timer = setTimeout(() => {
      setDebouncedQuery(query.trim());
    }, 320);
    return () => clearTimeout(timer);
  }, [query]);

  const executeSearch = useCallback(async (searchText: string) => {
    setIsLoading(true);
    setErrorMessage(null);

    try {
      const [userPage, postPage] = await Promise.all([
        usersApi.search(searchText, null, 12),
        postsApi.getFeed({
          feed: "Explore",
          q: searchText.length > 0 ? searchText : undefined,
          limit: 15,
        }),
      ]);

      setUsers(userPage.items);
      setUsersNextCursor(userPage.nextCursor);
      setUsersHasMore(userPage.hasMore);

      setPosts(postPage.items);
      setPostsNextCursor(postPage.nextCursor);
      setPostsHasMore(postPage.hasMore);
    } catch (err: unknown) {
      setErrorMessage(getErrorMessage(err, "Arama sonuçları yüklenemedi."));
    } finally {
      setIsLoading(false);
    }
  }, []);

  useEffect(() => {
    void executeSearch(debouncedQuery);
  }, [debouncedQuery, executeSearch]);

  const handleSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setDebouncedQuery(query.trim());
  };

  const handleLoadMoreUsers = async () => {
    if (!usersNextCursor || isLoadingMoreUsers) {
      return;
    }
    setIsLoadingMoreUsers(true);
    try {
      const page = await usersApi.search(debouncedQuery, usersNextCursor, 12);
      setUsers((prev) => [...prev, ...page.items]);
      setUsersNextCursor(page.nextCursor);
      setUsersHasMore(page.hasMore);
    } catch (err: unknown) {
      showToast(getErrorMessage(err, "Daha fazla kullanıcı yüklenemedi."), "danger");
    } finally {
      setIsLoadingMoreUsers(false);
    }
  };

  const handleLoadMorePosts = async () => {
    if (!postsNextCursor || isLoadingMorePosts) {
      return;
    }
    setIsLoadingMorePosts(true);
    try {
      const page = await postsApi.getFeed({
        feed: "Explore",
        q: debouncedQuery.length > 0 ? debouncedQuery : undefined,
        cursor: postsNextCursor,
        limit: 15,
      });
      setPosts((prev) => [...prev, ...page.items]);
      setPostsNextCursor(page.nextCursor);
      setPostsHasMore(page.hasMore);
    } catch (err: unknown) {
      showToast(getErrorMessage(err, "Daha fazla gönderi yüklenemedi."), "danger");
    } finally {
      setIsLoadingMorePosts(false);
    }
  };

  const handleToggleFollow = async (account: UserSummaryDto) => {
    if (!currentUser) {
      showToast("Takip etmek için giriş yapmalısın.", "info");
      router.push("/login?next=/search");
      return;
    }
    if (
      account.id === currentUser.id ||
      pendingFollowIdsRef.current.has(account.id)
    ) {
      return;
    }

    pendingFollowIdsRef.current.add(account.id);
    const previousFollowing = account.isFollowingByMe;
    const nextFollowing = !previousFollowing;

    setUsers((prev) =>
      prev.map((item) =>
        item.id === account.id ? { ...item, isFollowingByMe: nextFollowing } : item,
      ),
    );

    try {
      const status = nextFollowing
        ? await usersApi.follow(account.id)
        : await usersApi.unfollow(account.id);

      setUsers((prev) =>
        prev.map((item) =>
          item.id === account.id
            ? { ...item, isFollowingByMe: status.isFollowing }
            : item,
        ),
      );
      setPosts((prev) =>
        prev.map((post) =>
          post.author.id === account.id
            ? {
                ...post,
                author: { ...post.author, isFollowingByMe: status.isFollowing },
              }
            : post,
        ),
      );
    } catch (err: unknown) {
      setUsers((prev) =>
        prev.map((item) =>
          item.id === account.id
            ? { ...item, isFollowingByMe: previousFollowing }
            : item,
        ),
      );
      showToast(getErrorMessage(err, "Takip durumu güncellenemedi."), "danger");
    } finally {
      pendingFollowIdsRef.current.delete(account.id);
    }
  };

  const handlePostUpdated = (updated: PostDto) => {
    setPosts((prev) => prev.map((item) => (item.id === updated.id ? updated : item)));
    setSelectedPost((prev) => (prev && prev.id === updated.id ? updated : prev));
  };

  const handlePostDeleted = (postId: string) => {
    setPosts((prev) => prev.filter((item) => item.id !== postId));
  };

  const handleCommentCountDelta = (postId: string, delta: number) => {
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
    setSelectedPost((prev) =>
      prev && prev.id === postId
        ? {
            ...prev,
            stats: {
              ...prev.stats,
              commentCount: Math.max(0, prev.stats.commentCount + delta),
            },
          }
        : prev,
    );
  };

  const showUsersSection = activeTab === "All" || activeTab === "Users";
  const showPostsSection = activeTab === "All" || activeTab === "Posts";
  const hasNoResults =
    !isLoading &&
    !errorMessage &&
    ((activeTab === "All" && users.length === 0 && posts.length === 0) ||
      (activeTab === "Users" && users.length === 0) ||
      (activeTab === "Posts" && posts.length === 0));

  return (
    <AppShell>
      <div className="container py-4">
        <div className="row justify-content-center">
          <div className="col-12 col-xl-10">
            {/* Arama Çubuğu */}
            <header className="mb-3">
              <h1 className="h4 fw-bold mb-3">Ara &amp; Keşfet</h1>
              <form onSubmit={handleSubmit} role="search">
                <div className="input-group">
                  <span className="input-group-text rl-input border-end-0 text-secondary">
                    <i className="bi bi-search" aria-hidden="true" />
                  </span>
                  <input
                    type="search"
                    className="form-control rl-input border-start-0"
                    placeholder="Kullanıcı adı, görünen ad veya gönderi açıklaması ara..."
                    value={query}
                    onChange={(e) => setQuery(e.target.value)}
                    aria-label="Kullanıcı veya içerik ara"
                  />
                  {query.length > 0 ? (
                    <button
                      type="button"
                      className="btn btn-outline-secondary rl-btn-touch-square"
                      onClick={() => setQuery("")}
                      aria-label="Aramayı temizle"
                    >
                      <i className="bi bi-x-lg" aria-hidden="true" />
                    </button>
                  ) : null}
                </div>
              </form>
            </header>

            {/* Filtre Sekmeleri */}
            <div
              className="d-flex border-bottom border-secondary-subtle mb-4 gap-2"
              role="tablist"
              aria-label="Arama kategorileri"
            >
              {(
                [
                  { key: "All", label: "Tümü" },
                  { key: "Users", label: "Kullanıcılar" },
                  { key: "Posts", label: "Gönderiler" },
                ] as const
              ).map((tab) => (
                <button
                  key={tab.key}
                  type="button"
                  role="tab"
                  aria-selected={activeTab === tab.key}
                  className={`rl-feed-tab ${
                    activeTab === tab.key ? "rl-feed-tab-active" : ""
                  }`}
                  onClick={() => setActiveTab(tab.key)}
                >
                  {tab.label}
                </button>
              ))}
            </div>

            {isLoading ? (
              <div className="d-flex flex-column gap-4">
                <div className="row g-2">
                  {[1, 2, 3].map((item) => (
                    <div key={item} className="col-12 col-md-6 col-lg-4">
                      <div className="rl-card p-3 d-flex align-items-center gap-2">
                        <div className="rl-skeleton rl-skeleton-avatar" />
                        <div className="flex-grow-1 d-flex flex-column gap-1">
                          <div className="rl-skeleton rl-skeleton-line-md w-75" />
                          <div className="rl-skeleton rl-skeleton-line-sm w-50" />
                        </div>
                      </div>
                    </div>
                  ))}
                </div>
                <div className="rl-grid-3">
                  {[1, 2, 3, 4, 5, 6].map((idx) => (
                    <div key={idx} className="rl-skeleton rl-grid-tile" />
                  ))}
                </div>
              </div>
            ) : errorMessage ? (
              <div className="rl-card p-5 text-center">
                <i
                  className="bi bi-exclamation-triangle fs-1 text-danger d-block mb-3"
                  aria-hidden="true"
                />
                <h2 className="h5 fw-bold mb-2">Sonuçlar Yüklenemedi</h2>
                <p className="text-secondary small mb-4">{errorMessage}</p>
                <button
                  type="button"
                  className="btn rl-btn-accent px-4"
                  onClick={() => void executeSearch(debouncedQuery)}
                >
                  Tekrar Dene
                </button>
              </div>
            ) : hasNoResults ? (
              <div className="rl-card p-5 text-center text-secondary">
                <i className="bi bi-search fs-1 d-block mb-2" aria-hidden="true" />
                <p className="fw-semibold text-light mb-1">Sonuç bulunamadı</p>
                <p className="small mb-0">
                  Farklı bir kullanıcı adı veya anahtar kelime deneyebilirsin.
                </p>
              </div>
            ) : (
              <div className="d-flex flex-column gap-4">
                {showUsersSection && users.length > 0 ? (
                  <section aria-label="Kullanıcılar">
                    <h2 className="h6 fw-bold text-secondary text-uppercase mb-3">
                      {debouncedQuery ? "Kullanıcılar" : "Öne Çıkan Hesaplar"}
                    </h2>
                    <div className="row g-2">
                      {users.map((account) => {
                        const isSelf = currentUser?.id === account.id;
                        return (
                          <div key={account.id} className="col-12 col-md-6 col-lg-4">
                            <div className="rl-card p-3 d-flex align-items-center justify-content-between gap-2 h-100">
                              <Link
                                href={`/profile/${encodeURIComponent(account.userName)}`}
                                className="d-flex align-items-center gap-2 text-decoration-none min-w-0 flex-grow-1"
                              >
                                <Avatar
                                  src={account.avatarUrl}
                                  displayName={account.displayName}
                                  userName={account.userName}
                                  size="md"
                                />
                                <div className="min-w-0">
                                  <div className="fw-semibold small text-truncate">
                                    {account.displayName}
                                  </div>
                                  <div className="text-secondary small text-truncate">
                                    @{account.userName}
                                  </div>
                                </div>
                              </Link>

                              {!isSelf ? (
                                <button
                                  type="button"
                                  className={`btn btn-sm rl-btn-touch flex-shrink-0 ${
                                    account.isFollowingByMe
                                      ? "btn-outline-secondary"
                                      : "rl-btn-accent"
                                  }`}
                                  onClick={() => void handleToggleFollow(account)}
                                >
                                  {account.isFollowingByMe ? "Takipte" : "Takip Et"}
                                </button>
                              ) : null}
                            </div>
                          </div>
                        );
                      })}
                    </div>

                    {usersHasMore && activeTab === "Users" ? (
                      <div className="text-center mt-3">
                        <button
                          type="button"
                          className="btn btn-outline-light btn-sm rl-btn-touch"
                          onClick={() => void handleLoadMoreUsers()}
                          disabled={isLoadingMoreUsers}
                        >
                          {isLoadingMoreUsers ? "Yükleniyor..." : "Daha Fazla Kullanıcı"}
                        </button>
                      </div>
                    ) : null}
                  </section>
                ) : null}

                {showPostsSection && posts.length > 0 ? (
                  <section aria-label="Gönderiler">
                    <h2 className="h6 fw-bold text-secondary text-uppercase mb-3">
                      {debouncedQuery ? "Eşleşen Gönderiler" : "Keşfet Akışı"}
                    </h2>
                    <PostGrid
                      posts={posts}
                      onSelectPost={(post) => setSelectedPost(post)}
                    />

                    {postsHasMore ? (
                      <div className="text-center mt-4">
                        <button
                          type="button"
                          className="btn btn-outline-light rl-btn-touch px-4"
                          onClick={() => void handleLoadMorePosts()}
                          disabled={isLoadingMorePosts}
                        >
                          {isLoadingMorePosts ? "Yükleniyor..." : "Daha Fazla Gönderi"}
                        </button>
                      </div>
                    ) : null}
                  </section>
                ) : null}
              </div>
            )}
          </div>
        </div>
      </div>

      <PostDetailModal
        post={selectedPost}
        onClose={() => setSelectedPost(null)}
        onOpenComments={(post) => setCommentPost(post)}
        onPostUpdated={handlePostUpdated}
        onPostDeleted={handlePostDeleted}
      />

      <CommentDrawer
        postId={commentPost?.id ?? null}
        postAuthorId={commentPost?.author.id ?? null}
        isOpen={commentPost !== null}
        onClose={() => setCommentPost(null)}
        onCommentCountDelta={handleCommentCountDelta}
      />
    </AppShell>
  );
}
