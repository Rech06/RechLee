import { NextResponse } from "next/server";
import {
  fetchBackend,
  refreshBackendTokens,
} from "@/lib/bff/api-client";
import {
  clearAuthCookies,
  readAuthTokensFromCookies,
} from "@/lib/bff/cookies";

export const dynamic = "force-dynamic";

async function sendBackendLogout(
  accessToken: string,
  refreshToken: string,
): Promise<Response | null> {
  return fetchBackend("/api/v1/auth/logout", {
    method: "POST",
    headers: {
      "Content-Type": "application/json",
      Authorization: `Bearer ${accessToken}`,
    },
    body: JSON.stringify({ refreshToken }),
  });
}

export async function POST(request: Request): Promise<NextResponse> {
  const { accessToken, refreshToken } = await readAuthTokensFromCookies();

  if (refreshToken) {
    let shouldAttemptRefresh = !accessToken;

    if (accessToken) {
      const logoutResponse = await sendBackendLogout(accessToken, refreshToken);
      if (logoutResponse?.status === 401) {
        shouldAttemptRefresh = true;
      } else if (logoutResponse && !logoutResponse.ok) {
        console.warn(
          `Backend /api/v1/auth/logout returned status ${logoutResponse.status}`,
        );
      }
    }

    if (shouldAttemptRefresh) {
      const refreshResult = await refreshBackendTokens(refreshToken);
      if (refreshResult.ok) {
        const retryResponse = await sendBackendLogout(
          refreshResult.data.accessToken,
          refreshResult.data.refreshToken,
        );
        if (retryResponse && !retryResponse.ok) {
          console.warn(
            `Backend /api/v1/auth/logout after refresh returned status ${retryResponse.status}`,
          );
        }
      } else {
        console.warn(
          `Refresh token rotation during logout failed with status ${refreshResult.status}`,
        );
      }
    }
  }

  const response = new NextResponse(null, { status: 204 });
  clearAuthCookies(response, request);
  return response;
}
