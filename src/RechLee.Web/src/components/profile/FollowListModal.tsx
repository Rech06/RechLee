"use client";

import Link from "next/link";
import { useCallback, useEffect, useState } from "react";
import { useAuth } from "@/components/providers/AuthProvider";
import { useToast } from "@/components/providers/ToastProvider";
import { Avatar } from "@/components/ui/Avatar";
import { getErrorMessage, usersApi } from "@/lib/api/client";
import type { UserSummaryDto } from "@/types/api";

export type FollowListMode = "followers" | "following";

interface FollowListModalProps {
  username: string;
  mode: FollowListMode | null;
  onClose: () => void;
  onOwnFollowingDelta?: (delta: number) => void;
}

export function FollowListModal({
  username,
  mode,
  onClose,
  onOwnFollowingDelta,
}: FollowListModalProps) {
  const { user: currentUser } = useAuth();
  const { showToast } = useToast();

  const [items, setItems] = useState<UserSummaryDto[]>([]);
  const [nextCursor, setNextCursor] = useState<string | null>(null);
  const [hasMore, setHasMore] = useState(false);
  const [isLoading, setIsLoading] = useState(false);
  const [isLoadingMore, setIsLoadingMore] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [pendingUserIds, setPendingUserIds] = useState<Set<string>>(new Set());

  const loadList = useCallback(
    async (targetMode: FollowListMode) => {
      setIsLoading(true);
      setErrorMessage(null);
      try {
        const page =
          targetMode === "followers"
            ? await usersApi.getFollowers(username, null, 20)
            : await usersApi.getFollowing(username, null, 20);
        setItems(page.items);
        setNextCursor(page.nextCursor);
        setHasMore(page.hasMore);
      } catch (err: unknown) {
        setErrorMessage(getErrorMessage(err, "Liste yüklenemedi."));
      } finally {
        setIsLoading(false);
      }
    },
    [username],
  );

  useEffect(() => {
    if (!mode) {
      return;
    }
    setItems([]);
    setNextCursor(null);
    setHasMore(false);
    void loadList(mode);
  }, [loadList, mode]);

  useEffect(() => {
    if (!mode) {
      return;
    }
    const onKeyDown = (e: KeyboardEvent) => {
      if (e.key === "Escape") {
        onClose();
      }
    };
    window.addEventListener("keydown", onKeyDown);
    return () => window.removeEventListener("keydown", onKeyDown);
  }, [mode, onClose]);

  if (!mode) {
    return null;
  }

  const handleLoadMore = async () => {
    if (!nextCursor || isLoadingMore) {
      return;
    }
    setIsLoadingMore(true);
    try {
      const page =
        mode === "followers"
          ? await usersApi.getFollowers(username, nextCursor, 20)
          : await usersApi.getFollowing(username, nextCursor, 20);
      setItems((prev) => [...prev, ...page.items]);
      setNextCursor(page.nextCursor);
      setHasMore(page.hasMore);
    } catch (err: unknown) {
      showToast(getErrorMessage(err, "Daha fazla kullanıcı yüklenemedi."), "danger");
    } finally {
      setIsLoadingMore(false);
    }
  };

  const handleToggleFollow = async (target: UserSummaryDto) => {
    if (!currentUser) {
      showToast("Takip etmek için giriş yapmalısın.", "info");
      return;
    }
    if (target.id === currentUser.id || pendingUserIds.has(target.id)) {
      return;
    }

    const previousFollowing = target.isFollowingByMe;
    const nextFollowing = !previousFollowing;

    setPendingUserIds((prev) => new Set(prev).add(target.id));
    setItems((prev) =>
      prev.map((item) =>
        item.id === target.id ? { ...item, isFollowingByMe: nextFollowing } : item,
      ),
    );
    onOwnFollowingDelta?.(nextFollowing ? 1 : -1);

    try {
      const status = nextFollowing
        ? await usersApi.follow(target.id)
        : await usersApi.unfollow(target.id);

      setItems((prev) =>
        prev.map((item) =>
          item.id === target.id
            ? { ...item, isFollowingByMe: status.isFollowing }
            : item,
        ),
      );
    } catch (err: unknown) {
      setItems((prev) =>
        prev.map((item) =>
          item.id === target.id
            ? { ...item, isFollowingByMe: previousFollowing }
            : item,
        ),
      );
      onOwnFollowingDelta?.(nextFollowing ? -1 : 1);
      showToast(getErrorMessage(err, "Takip işlemi tamamlanamadı."), "danger");
    } finally {
      setPendingUserIds((prev) => {
        const next = new Set(prev);
        next.delete(target.id);
        return next;
      });
    }
  };

  const title = mode === "followers" ? "Takipçiler" : "Takip Edilenler";

  return (
    <>
      <div className="rl-backdrop" onClick={onClose} aria-hidden="true" />
      <div
        className="rl-modal-dialog-wrap"
        role="dialog"
        aria-modal="true"
        aria-label={title}
      >
        <div className="rl-modal-panel">
          <header className="d-flex align-items-center justify-content-between px-3 py-2 border-bottom border-secondary-subtle">
            <h2 className="h6 fw-bold mb-0">{title}</h2>
            <button
              type="button"
              className="rl-icon-btn text-secondary"
              onClick={onClose}
              aria-label="Listeyi kapat"
            >
              <i className="bi bi-x-lg" aria-hidden="true" />
            </button>
          </header>

          <div className="p-3 rl-scroll-area flex-grow-1">
            {isLoading ? (
              <div className="d-flex flex-column gap-3">
                {[1, 2, 3].map((row) => (
                  <div key={row} className="d-flex align-items-center gap-2">
                    <div className="rl-skeleton rl-skeleton-avatar" />
                    <div className="flex-grow-1 d-flex flex-column gap-1">
                      <div className="rl-skeleton rl-skeleton-line-md w-50" />
                      <div className="rl-skeleton rl-skeleton-line-sm w-25" />
                    </div>
                  </div>
                ))}
              </div>
            ) : errorMessage ? (
              <div className="text-center py-4">
                <p className="text-danger small mb-3">{errorMessage}</p>
                <button
                  type="button"
                  className="btn btn-outline-light btn-sm rl-btn-touch"
                  onClick={() => void loadList(mode)}
                >
                  Tekrar Dene
                </button>
              </div>
            ) : items.length === 0 ? (
              <div className="text-center py-5 text-secondary">
                <i className="bi bi-people fs-1 d-block mb-2" aria-hidden="true" />
                <p className="small mb-0">
                  {mode === "followers"
                    ? "Henüz takipçi bulunmuyor."
                    : "Henüz kimse takip edilmiyor."}
                </p>
              </div>
            ) : (
              <div className="d-flex flex-column gap-3">
                {items.map((account) => {
                  const isSelf = currentUser?.id === account.id;
                  const isPending = pendingUserIds.has(account.id);

                  return (
                    <div
                      key={account.id}
                      className="d-flex align-items-center justify-content-between gap-2"
                    >
                      <Link
                        href={`/profile/${encodeURIComponent(account.userName)}`}
                        onClick={onClose}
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
                          disabled={isPending}
                        >
                          {account.isFollowingByMe ? "Takip Ediliyor" : "Takip Et"}
                        </button>
                      ) : null}
                    </div>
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
                      {isLoadingMore ? "Yükleniyor..." : "Daha Fazla Göster"}
                    </button>
                  </div>
                ) : null}
              </div>
            )}
          </div>
        </div>
      </div>
    </>
  );
}
