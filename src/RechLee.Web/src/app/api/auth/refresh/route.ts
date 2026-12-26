import { NextResponse } from "next/server";
import {
  createProblemResponse,
  refreshBackendTokens,
} from "@/lib/bff/api-client";
import {
  clearAuthCookies,
  readAuthTokensFromCookies,
  setAuthCookies,
} from "@/lib/bff/cookies";

export const dynamic = "force-dynamic";

export async function POST(request: Request): Promise<NextResponse> {
  const { refreshToken } = await readAuthTokensFromCookies();

  if (!refreshToken) {
    const response = createProblemResponse(
      {
        title: "Yetkisiz erişim.",
        status: 401,
        detail: "Aktif oturum yenileme anahtarı bulunamadı.",
        errorCode: "REFRESH_TOKEN_MISSING",
      },
      401,
    );
    clearAuthCookies(response, request);
    return response;
  }

  const refreshResult = await refreshBackendTokens(refreshToken);

  if (!refreshResult.ok) {
    if (refreshResult.status === 503) {
      return createProblemResponse(refreshResult.problem, 503);
    }

    const response = createProblemResponse(
      {
        ...refreshResult.problem,
        status: 401,
      },
      401,
    );
    clearAuthCookies(response, request);
    return response;
  }

  const response = NextResponse.json(
    { user: refreshResult.data.user },
    { status: 200 },
  );
  setAuthCookies(
    response,
    refreshResult.data.accessToken,
    refreshResult.data.refreshToken,
    request,
  );
  return response;
}
