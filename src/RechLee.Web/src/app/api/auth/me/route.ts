import { NextResponse } from "next/server";
import {
  createInvalidBackendResponseProblem,
  createProblemResponse,
  createServiceUnavailableProblem,
  fetchBackend,
  parseJsonSafe,
  parseProblemDetails,
  refreshBackendTokens,
} from "@/lib/bff/api-client";
import {
  clearAuthCookies,
  readAuthTokensFromCookies,
  setAuthCookies,
} from "@/lib/bff/cookies";
import type { AuthUserDto } from "@/types/api";

export const dynamic = "force-dynamic";

async function fetchCurrentUser(accessToken: string): Promise<Response | null> {
  return fetchBackend("/api/v1/auth/me", {
    method: "GET",
    headers: {
      Authorization: `Bearer ${accessToken}`,
      Accept: "application/json",
    },
  });
}

export async function GET(request: Request): Promise<NextResponse> {
  const { accessToken, refreshToken } = await readAuthTokensFromCookies();

  if (!accessToken && !refreshToken) {
    return createProblemResponse(
      {
        title: "Yetkisiz erişim.",
        status: 401,
        detail: "Aktif kullanıcı oturumu bulunamadı.",
        errorCode: "UNAUTHORIZED",
      },
      401,
    );
  }

  if (accessToken) {
    const meResponse = await fetchCurrentUser(accessToken);
    if (!meResponse) {
      return createProblemResponse(createServiceUnavailableProblem(), 503);
    }

    if (meResponse.ok) {
      const parsedUser = await parseJsonSafe<AuthUserDto>(meResponse);
      if (!parsedUser.ok) {
        return createProblemResponse(
          createInvalidBackendResponseProblem("Kullanıcı bilgisi okunamadı."),
          502,
        );
      }
      return NextResponse.json({ user: parsedUser.data }, { status: 200 });
    }

    if (meResponse.status !== 401) {
      const problem = await parseProblemDetails(meResponse);
      return createProblemResponse(problem);
    }
  }

  if (!refreshToken) {
    const unauthorizedResponse = createProblemResponse(
      {
        title: "Yetkisiz erişim.",
        status: 401,
        detail: "Oturumunuz sona ermiş. Lütfen yeniden giriş yapınız.",
        errorCode: "UNAUTHORIZED",
      },
      401,
    );
    clearAuthCookies(unauthorizedResponse, request);
    return unauthorizedResponse;
  }

  const refreshResult = await refreshBackendTokens(refreshToken);
  if (!refreshResult.ok) {
    if (refreshResult.status === 503) {
      return createProblemResponse(refreshResult.problem, 503);
    }

    const failedResponse = createProblemResponse(
      {
        ...refreshResult.problem,
        status: 401,
      },
      401,
    );
    clearAuthCookies(failedResponse, request);
    return failedResponse;
  }

  const retryResponse = await fetchCurrentUser(refreshResult.data.accessToken);
  if (!retryResponse) {
    return createProblemResponse(createServiceUnavailableProblem(), 503);
  }

  if (!retryResponse.ok) {
    const problem = await parseProblemDetails(
      retryResponse,
      "Yetkisiz erişim.",
      "Kullanıcı oturumu doğrulanamadı.",
    );
    const response = createProblemResponse({ ...problem, status: 401 }, 401);
    clearAuthCookies(response, request);
    return response;
  }

  const parsedRetryUser = await parseJsonSafe<AuthUserDto>(retryResponse);
  if (!parsedRetryUser.ok) {
    const badGatewayResponse = createProblemResponse(
      createInvalidBackendResponseProblem("Kullanıcı bilgisi okunamadı."),
      502,
    );
    clearAuthCookies(badGatewayResponse, request);
    return badGatewayResponse;
  }

  const response = NextResponse.json({ user: parsedRetryUser.data }, { status: 200 });
  setAuthCookies(
    response,
    refreshResult.data.accessToken,
    refreshResult.data.refreshToken,
    request,
  );
  return response;
}
