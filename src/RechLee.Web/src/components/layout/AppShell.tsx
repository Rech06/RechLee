"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useCallback, useEffect, useState, type ReactNode } from "react";
import { useAuth } from "@/components/providers/AuthProvider";
import { useRealtime } from "@/components/providers/RealtimeProvider";
import { useToast } from "@/components/providers/ToastProvider";
import { Avatar } from "@/components/ui/Avatar";
import { MESSAGES_UPDATED_EVENT, messagesApi } from "@/lib/api/client";

const UNREAD_POLL_INTERVAL_MS = 12000;

interface AppShellProps {
  children: ReactNode;
  fullHeightViewport?: boolean;
}

export function AppShell({ children, fullHeightViewport = false }: AppShellProps) {
  const pathname = usePathname();
  const router = useRouter();
  const { user, isLoading, logout } = useAuth();
  const { incomingCall } = useRealtime();
  const { showToast } = useToast();
  const [isLoggingOut, setIsLoggingOut] = useState(false);
  const [unreadMessagesCount, setUnreadMessagesCount] = useState(0);

  const profileHref = user ? `/profile/${encodeURIComponent(user.userName)}` : "/profile";
  const isFeedActive = pathname === "/";
  const isSearchActive = pathname.startsWith("/search");
  const isCreateActive = pathname.startsWith("/create");
  const isMessagesActive = pathname.startsWith("/messages");
  const isProfileActive = pathname.startsWith("/profile");

  const refreshUnreadCount = useCallback(async () => {
    if (!user) {
      setUnreadMessagesCount(0);
      return;
    }

    try {
      const result = await messagesApi.getUnreadCount();
      setUnreadMessagesCount(Math.max(0, result.unreadCount));
    } catch (err: unknown) {
      console.debug("Unread message count refresh skipped:", err);
    }
  }, [user]);

  useEffect(() => {
    if (isLoading || !user) {
      setUnreadMessagesCount(0);
      return;
    }

    void refreshUnreadCount();

    const intervalId = setInterval(() => {
      if (document.visibilityState === "visible") {
        void refreshUnreadCount();
      }
    }, UNREAD_POLL_INTERVAL_MS);

    const handleVisibilityChange = () => {
      if (document.visibilityState === "visible") {
        void refreshUnreadCount();
      }
    };

    const handleMessagesUpdated = () => {
      void refreshUnreadCount();
    };

    document.addEventListener("visibilitychange", handleVisibilityChange);
    window.addEventListener(MESSAGES_UPDATED_EVENT, handleMessagesUpdated);

    return () => {
      clearInterval(intervalId);
      document.removeEventListener("visibilitychange", handleVisibilityChange);
      window.removeEventListener(MESSAGES_UPDATED_EVENT, handleMessagesUpdated);
    };
  }, [isLoading, refreshUnreadCount, user]);

  const totalBadgeCount = unreadMessagesCount + (incomingCall ? 1 : 0);
  const formattedUnreadBadge =
    totalBadgeCount > 99 ? "99+" : String(totalBadgeCount);
  const messagesAriaLabel = (() => {
    const details: string[] = [];
    if (unreadMessagesCount > 0) {
      details.push(`${unreadMessagesCount} okunmamış`);
    }
    if (incomingCall) {
      details.push("gelen arama");
    }
    return details.length > 0 ? `Mesajlar (${details.join(", ")})` : "Mesajlar";
  })();

  const handleLogout = async () => {
    setIsLoggingOut(true);
    try {
      await logout();
      showToast("Oturumunuz güvenli şekilde kapatıldı.", "info");
      router.push("/");
    } catch (err: unknown) {
      console.error("Logout failed:", err);
      showToast("Çıkış yapılırken bir sorun oluştu.", "danger");
    } finally {
      setIsLoggingOut(false);
    }
  };

  return (
    <div className="rl-shell">
      {/* Masaüstü Sol Sabit Gezinme Rayı */}
      <aside className="rl-sidebar d-none d-md-flex flex-column justify-content-between">
        <div>
          <Link href="/" className="rl-brand-mark mb-4 px-2 py-1 d-inline-flex">
            <span className="rl-brand-badge" aria-hidden="true">
              R
            </span>
            <span>RechLee</span>
          </Link>

          <nav aria-label="Ana gezinme" className="d-flex flex-column gap-2">
            <Link
              href="/"
              className={`rl-nav-link ${isFeedActive ? "rl-nav-link-active" : ""}`}
            >
              <i
                className={`bi ${isFeedActive ? "bi-collection-play-fill" : "bi-collection-play"} fs-5`}
                aria-hidden="true"
              />
              <span>Akış</span>
            </Link>

            <Link
              href="/search"
              className={`rl-nav-link ${isSearchActive ? "rl-nav-link-active" : ""}`}
            >
              <i
                className={`bi ${isSearchActive ? "bi-compass-fill" : "bi-search"} fs-5`}
                aria-hidden="true"
              />
              <span>Ara &amp; Keşfet</span>
            </Link>

            <Link
              href="/create"
              className={`rl-nav-link ${isCreateActive ? "rl-nav-link-active" : ""}`}
            >
              <i
                className={`bi ${isCreateActive ? "bi-plus-square-fill" : "bi-plus-square"} fs-5`}
                aria-hidden="true"
              />
              <span>Oluştur</span>
            </Link>

            <Link
              href="/messages"
              className={`rl-nav-link ${isMessagesActive ? "rl-nav-link-active" : ""}`}
              aria-label={messagesAriaLabel}
            >
              <i
                className={`bi ${isMessagesActive ? "bi-chat-text-fill" : "bi-chat-text"} fs-5`}
                aria-hidden="true"
              />
              <span className="flex-grow-1">Mesajlar</span>
              {totalBadgeCount > 0 ? (
                <span className="badge rounded-pill rl-unread-badge">
                  {formattedUnreadBadge}
                </span>
              ) : null}
            </Link>

            <Link
              href={profileHref}
              className={`rl-nav-link ${isProfileActive ? "rl-nav-link-active" : ""}`}
            >
              <i
                className={`bi ${isProfileActive ? "bi-person-fill" : "bi-person-circle"} fs-5`}
                aria-hidden="true"
              />
              <span>Profil</span>
            </Link>
          </nav>
        </div>

        <div className="pt-3 border-top border-secondary-subtle">
          {isLoading ? (
            <div className="rl-skeleton rl-skeleton-user-pill w-100" />
          ) : user ? (
            <div className="d-flex flex-column gap-2">
              <Link
                href={profileHref}
                className="d-flex align-items-center gap-2 text-decoration-none p-2 rounded-3 rl-surface-elevated"
              >
                <Avatar
                  src={user.avatarUrl}
                  displayName={user.displayName}
                  userName={user.userName}
                  size="sm"
                />
                <div className="min-w-0 flex-grow-1">
                  <div className="fw-semibold small text-truncate">{user.displayName}</div>
                  <div className="text-secondary small text-truncate">@{user.userName}</div>
                </div>
              </Link>
              <button
                type="button"
                className="btn btn-outline-secondary btn-sm rl-btn-touch w-100 d-flex align-items-center justify-content-center gap-2"
                onClick={() => void handleLogout()}
                disabled={isLoggingOut}
                aria-label="Oturumu kapat"
              >
                <i className="bi bi-box-arrow-right" aria-hidden="true" />
                <span>{isLoggingOut ? "Çıkılıyor..." : "Çıkış Yap"}</span>
              </button>
            </div>
          ) : (
            <div className="d-flex flex-column gap-2">
              <Link
                href="/login"
                className="btn rl-btn-accent w-100 d-flex align-items-center justify-content-center"
              >
                Giriş Yap
              </Link>
              <Link
                href="/register"
                className="btn btn-outline-light rl-btn-touch w-100 d-flex align-items-center justify-content-center"
              >
                Kayıt Ol
              </Link>
            </div>
          )}
        </div>
      </aside>

      {/* Ana İçerik Alanı */}
      <main className={`rl-main ${fullHeightViewport ? "" : "rl-main-padded"}`}>
        {children}
      </main>

      {/* Mobil Alt Sabit Gezinme Çubuğu */}
      <nav
        aria-label="Mobil alt gezinme"
        className="rl-bottom-nav d-flex d-md-none align-items-center justify-content-around px-1"
      >
        <Link
          href="/"
          className={`rl-bottom-nav-item ${isFeedActive ? "rl-bottom-nav-item-active" : ""}`}
          aria-label="Keşfet ve Akış"
        >
          <i
            className={`bi ${isFeedActive ? "bi-house-door-fill" : "bi-house-door"} fs-5`}
            aria-hidden="true"
          />
          <span>Keşfet</span>
        </Link>

        <Link
          href="/search"
          className={`rl-bottom-nav-item ${isSearchActive ? "rl-bottom-nav-item-active" : ""}`}
          aria-label="Ara"
        >
          <i
            className={`bi ${isSearchActive ? "bi-search-heart-fill" : "bi-search"} fs-5`}
            aria-hidden="true"
          />
          <span>Ara</span>
        </Link>

        <Link
          href="/create"
          className="rl-bottom-create-pill"
          aria-label="Yeni gönderi veya Reels paylaş"
        >
          <i className="bi bi-plus-lg" aria-hidden="true" />
        </Link>

        <Link
          href="/messages"
          className={`rl-bottom-nav-item ${isMessagesActive ? "rl-bottom-nav-item-active" : ""}`}
          aria-label={messagesAriaLabel}
        >
          <span className="position-relative d-inline-flex">
            <i
              className={`bi ${isMessagesActive ? "bi-chat-text-fill" : "bi-chat-text"} fs-5`}
              aria-hidden="true"
            />
            {totalBadgeCount > 0 ? (
              <span className="rl-bottom-unread-badge">{formattedUnreadBadge}</span>
            ) : null}
          </span>
          <span>Mesajlar</span>
        </Link>

        <Link
          href={profileHref}
          className={`rl-bottom-nav-item ${isProfileActive ? "rl-bottom-nav-item-active" : ""}`}
          aria-label="Profil"
        >
          <i
            className={`bi ${isProfileActive ? "bi-person-fill" : "bi-person"} fs-5`}
            aria-hidden="true"
          />
          <span>Profil</span>
        </Link>
      </nav>
    </div>
  );
}
