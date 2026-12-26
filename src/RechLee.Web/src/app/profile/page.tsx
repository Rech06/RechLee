"use client";

import { useRouter } from "next/navigation";
import { useEffect } from "react";
import { AppShell } from "@/components/layout/AppShell";
import { useAuth } from "@/components/providers/AuthProvider";

export const dynamic = "force-dynamic";

export default function ProfileRedirectPage() {
  const router = useRouter();
  const { user, isLoading } = useAuth();

  useEffect(() => {
    if (isLoading) {
      return;
    }

    if (user) {
      router.replace(`/profile/${encodeURIComponent(user.userName)}`);
    } else {
      router.replace("/login?next=/profile");
    }
  }, [isLoading, router, user]);

  return (
    <AppShell>
      <div className="container py-5">
        <div className="row justify-content-center">
          <div className="col-12 col-md-8">
            <div className="d-flex align-items-center gap-3 mb-4">
              <div className="rl-skeleton rl-skeleton-avatar-lg" />
              <div className="flex-grow-1 d-flex flex-column gap-2">
                <div className="rl-skeleton rl-skeleton-line-md w-50" />
                <div className="rl-skeleton rl-skeleton-line-sm w-25" />
              </div>
            </div>
            <div className="rl-grid-3">
              {[1, 2, 3, 4, 5, 6].map((idx) => (
                <div key={idx} className="rl-skeleton rl-grid-tile" />
              ))}
            </div>
          </div>
        </div>
      </div>
    </AppShell>
  );
}
