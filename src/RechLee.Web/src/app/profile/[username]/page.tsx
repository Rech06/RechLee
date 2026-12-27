"use client";

import Link from "next/link";
import { useParams, useRouter } from "next/navigation";
import { useCallback, useEffect, useState } from "react";
import { CommentDrawer } from "@/components/comments/CommentDrawer";
import { AppShell } from "@/components/layout/AppShell";
import { PostDetailModal } from "@/components/posts/PostDetailModal";
import { PostGrid } from "@/components/posts/PostGrid";
import { EditProfileModal } from "@/components/profile/EditProfileModal";
import {
  FollowListModal,
  type FollowListMode,
} from "@/components/profile/FollowListModal";
import { useAuth } from "@/components/providers/AuthProvider";
import { useToast } from "@/components/providers/ToastProvider";
import { Avatar } from "@/components/ui/Avatar";
import { getErrorMessage, usersApi } from "@/lib/api/client";
import { formatCompactCount, safeDecodeUriComponent } from "@/lib/utils/format";
import type { MediaType, PostDto, UserProfileDto } from "@/types/api";

export const dynamic = "force-dynamic";

type ProfileTab = "All" | MediaType;

export default function UserProfilePage() {
  const params = useParams<{ username: string }>();
  const router = useRouter();
  const rawUsername = params.username ?? "";
  const decodedUsername = safeDecodeUriComponent(rawUsername);
  const username = decodedUsername ? decodedUsername.trim() : "";
  const isInvalidUsername = decodedUsername === null || username.length === 0;

  const { user: currentUser, logout, updateCurrentUser } = useAuth();
  const { showToast } = useToast();

  const [profile, setProfile] = useState<UserProfileDto | null>(null);
  const [isProfileLoading, setIsProfileLoading] = useState(true);
  const [profileError, setProfileError] = useState<string | null>(null);

  const [activeTab, setActiveTab] = useState<ProfileTab>("All");
  const [posts, setPosts] = useState<PostDto[]>([]);
  const [nextCursor, setNextCursor] = useState<string | null>(null);
  const [hasMore, setHasMore] = useState(false);
  const [isPostsLoading, setIsPostsLoading] = useState(true);
  const [isLoadingMore, setIsLoadingMore] = useState(false);
  const [postsError, setPostsError] = useState<string | null>(null);

  const [isFollowPending, setIsFollowPending] = useState(false);
  const [isLoggingOut, setIsLoggingOut] = useState(false);

  const [followListMode, setFollowListMode] = useState<FollowListMode | null>(null);
  const [isEditOpen, setIsEditOpen] = useState(false);
  const [selectedPost, setSelectedPost] = useState<PostDto | null>(null);
  const [commentPost, setCommentPost] = useState<PostDto | null>(null);

  const loadProfile = useCallback(async () => {
    if (isInvalidUsername) {
      setProfile(null);
      setProfileError("Geçersiz kullanıcı adı.");
      setIsProfileLoading(false);
      return;
    }
    setIsProfileLoading(true);
    setProfileError(null);
    try {
      const data = await usersApi.getByUsername(username);
      setProfile(data);
    } catch (err: unknown) {
      setProfileError(getErrorMessage(err, "Profil yüklenemedi."));
    } finally {
      setIsProfileLoading(false);
    }
  }, [isInvalidUsername, username]);

  const loadPosts = useCallback(
    async (tab: ProfileTab) => {
      if (isInvalidUsername) {
        setPosts([]);
        setIsPostsLoading(false);
        return;
      }
      setIsPostsLoading(true);
      setPostsError(null);
      try {
        const page = await usersApi.getPosts(username, {
          mediaType: tab === "All" ? undefined : tab,
          limit: 15,
        });
        setPosts(page.items);
        setNextCursor(page.nextCursor);
        setHasMore(page.hasMore);
      } catch (err: unknown) {
        setPostsError(getErrorMessage(err, "Gönderiler yüklenemedi."));
      } finally {
        setIsPostsLoading(false);
      }
    },
    [isInvalidUsername, username],
  );

  useEffect(() => {
    void loadProfile();
  }, [loadProfile]);

  useEffect(() => {
    void loadPosts(activeTab);
  }, [activeTab, loadPosts]);

  const handleLoadMorePosts = async () => {
    if (!nextCursor || isLoadingMore) {
      return;
    }
    setIsLoadingMore(true);
    try {
      const page = await usersApi.getPosts(username, {
        mediaType: activeTab === "All" ? undefined : activeTab,
        cursor: nextCursor,
        limit: 15,
      });
      setPosts((prev) => [...prev, ...page.items]);
      setNextCursor(page.nextCursor);
      setHasMore(page.hasMore);
    } catch (err: unknown) {
      showToast(getErrorMessage(err, "Daha fazla gönderi yüklenemedi."), "danger");
    } finally {
      setIsLoadingMore(false);
    }
  };

  const handleToggleFollow = async () => {
    if (!profile) {
      return;
    }
    if (!currentUser) {
      showToast("Takip etmek için giriş yapmalısın.", "info");
      router.push(`/login?next=${encodeURIComponent(`/profile/${profile.userName}`)}`);
      return;
    }
    if (currentUser.id === profile.id || isFollowPending) {
      return;
    }

    const previousFollowing = profile.isFollowingByMe;
    const previousFollowerCount = profile.followerCount;
    const nextFollowing = !previousFollowing;

    setIsFollowPending(true);
    setProfile({
      ...profile,
      isFollowingByMe: nextFollowing,
      followerCount: Math.max(0, previousFollowerCount + (nextFollowing ? 1 : -1)),
    });

    try {
      const status = nextFollowing
        ? await usersApi.follow(profile.id)
        : await usersApi.unfollow(profile.id);

      setProfile((prev) =>
        prev
          ? {
              ...prev,
              isFollowingByMe: status.isFollowing,
              followerCount: status.followerCount,
            }
          : null,
      );
      setPosts((prev) =>
        prev.map((post) => ({
          ...post,
          author: { ...post.author, isFollowingByMe: status.isFollowing },
        })),
      );
    } catch (err: unknown) {
      setProfile((prev) =>
        prev
          ? {
              ...prev,
              isFollowingByMe: previousFollowing,
              followerCount: previousFollowerCount,
            }
          : null,
      );
      showToast(getErrorMessage(err, "Takip işlemi tamamlanamadı."), "danger");
    } finally {
      setIsFollowPending(false);
    }
  };

  const handleProfileUpdated = (updated: UserProfileDto) => {
    const previousUsername = profile?.userName;
    setProfile(updated);
    updateCurrentUser((prev) =>
      prev && prev.id === updated.id
        ? {
            ...prev,
            userName: updated.userName,
            displayName: updated.displayName,
            avatarUrl: updated.avatarUrl,
          }
        : prev,
    );

    if (previousUsername && previousUsername !== updated.userName) {
      router.replace(`/profile/${encodeURIComponent(updated.userName)}`);
    }
  };

  const handleLogout = async () => {
    setIsLoggingOut(true);
    try {
      await logout();
      showToast("Oturumunuz kapatıldı.", "info");
      router.push("/");
    } catch (err: unknown) {
      console.error("Logout failed:", err);
      showToast("Çıkış yapılırken hata oluştu.", "danger");
    } finally {
      setIsLoggingOut(false);
    }
  };

  const handlePostUpdated = (updated: PostDto) => {
    setPosts((prev) => prev.map((item) => (item.id === updated.id ? updated : item)));
    setSelectedPost((prev) => (prev && prev.id === updated.id ? updated : prev));
  };

  const handlePostDeleted = (postId: string) => {
    setPosts((prev) => prev.filter((item) => item.id !== postId));
    setProfile((prev) =>
      prev ? { ...prev, postCount: Math.max(0, prev.postCount - 1) } : null,
    );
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

  const isOwnProfile = Boolean(currentUser && profile && currentUser.id === profile.id);

  return (
    <AppShell>
      <div className="container py-4">
        <div className="row justify-content-center">
          <div className="col-12 col-xl-10">
            {isProfileLoading ? (
              <div className="rl-card p-4 mb-4">
                <div className="d-flex align-items-center gap-3 flex-wrap">
                  <div className="rl-skeleton rl-skeleton-avatar-lg" />
                  <div className="flex-grow-1 d-flex flex-column gap-2">
                    <div className="rl-skeleton rl-skeleton-line-md w-50" />
                    <div className="rl-skeleton rl-skeleton-line-sm w-25" />
                    <div className="rl-skeleton rl-skeleton-line-sm w-75" />
                  </div>
                </div>
              </div>
            ) : profileError || !profile ? (
              <div className="rl-card p-5 text-center">
                <i
                  className="bi bi-person-x fs-1 text-danger d-block mb-3"
                  aria-hidden="true"
                />
                <h1 className="h5 fw-bold mb-2">Profil Yüklenemedi</h1>
                <p className="text-secondary small mb-4">
                  {profileError ?? "Kullanıcı bulunamadı."}
                </p>
                <div className="d-flex justify-content-center gap-2">
                  <button
                    type="button"
                    className="btn rl-btn-accent px-4"
                    onClick={() => void loadProfile()}
                  >
                    Tekrar Dene
                  </button>
                  <Link
                    href="/"
                    className="btn btn-outline-light rl-btn-touch px-4 d-inline-flex align-items-center"
                  >
                    Ana Akışa Dön
                  </Link>
                </div>
              </div>
            ) : (
              <>
                {/* Profil Üst Kartı */}
                <section className="rl-card p-3 p-md-4 mb-4">
                  <div className="d-flex flex-column flex-md-row align-items-start align-items-md-center gap-3 gap-md-4">
                    <Avatar
                      src={profile.avatarUrl}
                      displayName={profile.displayName}
                      userName={profile.userName}
                      size="lg"
                    />

                    <div className="flex-grow-1 min-w-0 w-100">
                      <div className="d-flex flex-wrap align-items-center justify-content-between gap-2 mb-2">
                        <div className="min-w-0">
                          <h1 className="h4 fw-bold mb-0 text-truncate">
                            {profile.displayName}
                          </h1>
                          <div className="text-secondary small">
                            @{profile.userName}
                          </div>
                        </div>

                        <div className="d-flex flex-wrap align-items-center gap-2">
                          {isOwnProfile ? (
                            <>
                              <button
                                type="button"
                                className="btn btn-outline-light btn-sm rl-btn-touch px-3"
                                onClick={() => setIsEditOpen(true)}
                              >
                                <i className="bi bi-pencil me-1" aria-hidden="true" />
                                Profili Düzenle
                              </button>
                              <button
                                type="button"
                                className="btn btn-outline-danger btn-sm rl-btn-touch px-3 d-md-none"
                                onClick={() => void handleLogout()}
                                disabled={isLoggingOut}
                                aria-label="Oturumu kapat"
                              >
                                <i
                                  className="bi bi-box-arrow-right me-1"
                                  aria-hidden="true"
                                />
                                {isLoggingOut ? "..." : "Çıkış"}
                              </button>
                            </>
                          ) : (
                            <>
                              <button
                                type="button"
                                className={`btn rl-btn-touch px-4 ${
                                  profile.isFollowingByMe
                                    ? "btn-outline-secondary"
                                    : "rl-btn-accent"
                                }`}
                                onClick={() => void handleToggleFollow()}
                                disabled={isFollowPending}
                              >
                                {profile.isFollowingByMe
                                  ? "Takip Ediliyor"
                                  : "Takip Et"}
                              </button>
                              <Link
                                href={`/messages?username=${encodeURIComponent(profile.userName)}`}
                                className="btn btn-outline-light rl-btn-touch px-3 d-inline-flex align-items-center gap-2"
                                aria-label={`@${profile.userName} kullanıcısına mesaj gönder`}
                              >
                                <i className="bi bi-chat-text" aria-hidden="true" />
                                <span>Mesaj Gönder</span>
                              </Link>
                            </>
                          )}
                        </div>
                      </div>

                      {profile.bio ? (
                        <p className="small mb-3 text-break">{profile.bio}</p>
                      ) : null}

                      {/* İstatistikler (Tıklanabilir Takipçi / Takip Edilenler) */}
                      <div className="d-flex flex-wrap align-items-center gap-3 gap-md-4">
                        <div className="py-1">
                          <span className="fw-bold me-1">
                            {formatCompactCount(profile.postCount)}
                          </span>
                          <span className="text-secondary small">Gönderi</span>
                        </div>

                        <button
                          type="button"
                          className="btn btn-link text-decoration-none text-reset p-0 rl-btn-touch d-inline-flex align-items-center"
                          onClick={() => setFollowListMode("followers")}
                        >
                          <span className="fw-bold me-1">
                            {formatCompactCount(profile.followerCount)}
                          </span>
                          <span className="text-secondary small">Takipçi</span>
                        </button>

                        <button
                          type="button"
                          className="btn btn-link text-decoration-none text-reset p-0 rl-btn-touch d-inline-flex align-items-center"
                          onClick={() => setFollowListMode("following")}
                        >
                          <span className="fw-bold me-1">
                            {formatCompactCount(profile.followingCount)}
                          </span>
                          <span className="text-secondary small">Takip Edilen</span>
                        </button>
                      </div>
                    </div>
                  </div>
                </section>

                {/* Gönderi Türü Sekmeleri */}
                <div
                  className="d-flex justify-content-center border-bottom border-secondary-subtle mb-3 gap-2"
                  role="tablist"
                  aria-label="Profil gönderi filtreleri"
                >
                  {(
                    [
                      { key: "All", label: "Tümü", icon: "bi-grid-3x3" },
                      { key: "ReelsVideo", label: "Reels", icon: "bi-film" },
                      { key: "Photo", label: "Fotoğraflar", icon: "bi-image" },
                    ] as const
                  ).map((tab) => (
                    <button
                      key={tab.key}
                      type="button"
                      role="tab"
                      aria-selected={activeTab === tab.key}
                      className={`rl-feed-tab d-inline-flex align-items-center gap-2 ${
                        activeTab === tab.key ? "rl-feed-tab-active" : ""
                      }`}
                      onClick={() => setActiveTab(tab.key)}
                    >
                      <i className={`bi ${tab.icon}`} aria-hidden="true" />
                      <span>{tab.label}</span>
                    </button>
                  ))}
                </div>

                {/* 3 Sütunlu Medya Izgarası */}
                {isPostsLoading ? (
                  <div className="rl-grid-3">
                    {[1, 2, 3, 4, 5, 6].map((idx) => (
                      <div
                        key={idx}
                        className={`rl-skeleton rl-grid-tile ${
                          activeTab === "ReelsVideo" ? "rl-grid-tile-reels" : ""
                        }`}
                      />
                    ))}
                  </div>
                ) : postsError ? (
                  <div className="rl-card p-4 text-center">
                    <p className="text-danger small mb-3">{postsError}</p>
                    <button
                      type="button"
                      className="btn btn-outline-light btn-sm rl-btn-touch"
                      onClick={() => void loadPosts(activeTab)}
                    >
                      Tekrar Dene
                    </button>
                  </div>
                ) : posts.length === 0 ? (
                  <div className="rl-card p-5 text-center text-secondary">
                    <i
                      className="bi bi-camera fs-1 d-block mb-2"
                      aria-hidden="true"
                    />
                    <p className="fw-semibold text-light mb-1">
                      Henüz içerik bulunmuyor
                    </p>
                    <p className="small mb-3">
                      {isOwnProfile
                        ? "İlk Reels videonu veya fotoğrafını paylaşabilirsin."
                        : "Bu kategoride henüz paylaşım yapılmamış."}
                    </p>
                    {isOwnProfile ? (
                      <Link
                        href="/create"
                        className="btn rl-btn-accent btn-sm px-4 d-inline-flex align-items-center"
                      >
                        Paylaşım Oluştur
                      </Link>
                    ) : null}
                  </div>
                ) : (
                  <>
                    <PostGrid
                      posts={posts}
                      isReelsAspect={activeTab === "ReelsVideo"}
                      onSelectPost={(post) => setSelectedPost(post)}
                    />
                    {hasMore ? (
                      <div className="text-center mt-4">
                        <button
                          type="button"
                          className="btn btn-outline-light rl-btn-touch px-4"
                          onClick={() => void handleLoadMorePosts()}
                          disabled={isLoadingMore}
                        >
                          {isLoadingMore ? "Yükleniyor..." : "Daha Fazla Göster"}
                        </button>
                      </div>
                    ) : null}
                  </>
                )}

                {/* Modallar */}
                <FollowListModal
                  username={profile.userName}
                  mode={followListMode}
                  onClose={() => setFollowListMode(null)}
                  onOwnFollowingDelta={
                    isOwnProfile
                      ? (delta) =>
                          setProfile((prev) =>
                            prev
                              ? {
                                  ...prev,
                                  followingCount: Math.max(
                                    0,
                                    prev.followingCount + delta,
                                  ),
                                }
                              : null,
                          )
                      : undefined
                  }
                />

                {isOwnProfile ? (
                  <EditProfileModal
                    profile={profile}
                    isOpen={isEditOpen}
                    onClose={() => setIsEditOpen(false)}
                    onProfileUpdated={handleProfileUpdated}
                  />
                ) : null}
              </>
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
