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

const DEFAULT_API_BASE_URL = "http://localhost:5103";
const EXPIRY_LEEWAY_SECONDS = 60;

function applyNoStoreHeaders(response: NextResponse): NextResponse {
  response.headers.set("Cache-Control", "no-store, max-age=0");
  response.headers.set("Pragma", "no-cache");
  return response;
}

function resolveSignalRHubUrl(): string {
  const configured =
    process.env.NEXT_PUBLIC_API_BASE_URL?.trim() ||
    process.env.RECHLEE_API_BASE_URL?.trim() ||
    DEFAULT_API_BASE_URL;

  return `${configured.replace(/\/+$/, "")}/hubs/chat`;
}

function decodeBase64UrlToUtf8(segment: string): string {
  const base64 = segment.replace(/-/g, "+").replace(/_/g, "/");
  const paddingLength = (4 - (base64.length % 4)) % 4;
  const padded = base64.padEnd(base64.length + paddingLength, "=");
  return Buffer.from(padded, "base64").toString("utf8");
}

function isAccessTokenExpiredOrExpiring(
  token: string,
  leewaySeconds = EXPIRY_LEEWAY_SECONDS,
): boolean {
  const parts = token.split(".");
  if (parts.length !== 3 || !parts[1]) {
    return true;
  }

  try {
    const jsonText = decodeBase64UrlToUtf8(parts[1]);
    const payload: unknown = JSON.parse(jsonText);
    if (
      typeof payload !== "object" ||
      payload === null ||
      !("exp" in payload)
    ) {
      return true;
    }

    const exp = (payload as { exp: unknown }).exp;
    if (typeof exp !== "number" || !Number.isFinite(exp)) {
      return true;
    }

    return exp * 1000 <= Date.now() + leewaySeconds * 1000;
  } catch (err: unknown) {
    console.warn("Failed to inspect access token exp payload:", err);
    return true;
  }
}

export async function GET(request: Request): Promise<NextResponse> {
  const { accessToken, refreshToken } = await readAuthTokensFromCookies();
  const normalizedAccessToken = accessToken?.trim() || undefined;
  const normalizedRefreshToken = refreshToken?.trim() || undefined;

  if (!normalizedAccessToken && !normalizedRefreshToken) {
    return applyNoStoreHeaders(
      createProblemResponse(
        {
          title: "Yetkisiz erişim.",
          status: 401,
          detail: "Aktif kullanıcı oturumu bulunamadı.",
          errorCode: "UNAUTHORIZED",
        },
        401,
      ),
    );
  }

  const hubUrl = resolveSignalRHubUrl();

  if (
    normalizedAccessToken &&
    !isAccessTokenExpiredOrExpiring(normalizedAccessToken, EXPIRY_LEEWAY_SECONDS)
  ) {
    return applyNoStoreHeaders(
      NextResponse.json(
        {
          accessToken: normalizedAccessToken,
          hubUrl,
        },
        { status: 200 },
      ),
    );
  }

  if (!normalizedRefreshToken) {
    const unauthorizedResponse = createProblemResponse(
      {
        title: "Yetkisiz erişim.",
        status: 401,
        detail: "Oturumunuz sona ermiş. Lütfen yeniden giriş yapınız.",
        errorCode: "REFRESH_TOKEN_MISSING",
      },
      401,
    );
    clearAuthCookies(unauthorizedResponse, request);
    return applyNoStoreHeaders(unauthorizedResponse);
  }

  const refreshResult = await refreshBackendTokens(normalizedRefreshToken);
  if (!refreshResult.ok) {
    if (refreshResult.status === 503) {
      return applyNoStoreHeaders(
        createProblemResponse(refreshResult.problem, 503),
      );
    }

    if (refreshResult.status >= 500) {
      return applyNoStoreHeaders(
        createProblemResponse(refreshResult.problem, refreshResult.status),
      );
    }

    const failedResponse = createProblemResponse(
      {
        ...refreshResult.problem,
        status: 401,
      },
      401,
    );
    clearAuthCookies(failedResponse, request);
    return applyNoStoreHeaders(failedResponse);
  }

  const response = NextResponse.json(
    {
      accessToken: refreshResult.data.accessToken,
      hubUrl,
    },
    { status: 200 },
  );
  setAuthCookies(
    response,
    refreshResult.data.accessToken,
    refreshResult.data.refreshToken,
    request,
  );
  return applyNoStoreHeaders(response);
}
