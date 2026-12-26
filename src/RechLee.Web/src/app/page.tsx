import { Suspense } from "react";
import { ReelsFeed } from "@/components/feed/ReelsFeed";
import { AppShell } from "@/components/layout/AppShell";

export const dynamic = "force-dynamic";

export default function HomePage() {
  return (
    <AppShell fullHeightViewport>
      <Suspense
        fallback={
          <div className="rl-reels-page">
            <div className="rl-reels-slide px-3">
              <div className="rl-reels-stage d-flex flex-column justify-content-end p-4">
                <div className="rl-skeleton rl-skeleton-line-md w-50 mb-2" />
                <div className="rl-skeleton rl-skeleton-line-sm w-75 mb-4" />
              </div>
            </div>
          </div>
        }
      >
        <ReelsFeed />
      </Suspense>
    </AppShell>
  );
}
