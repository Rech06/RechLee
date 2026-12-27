import { NextResponse } from "next/server";
import {
  createProblemResponse,
  createServiceUnavailableProblem,
  fetchBackend,
  refreshBackendTokens,
} from "@/lib/bff/api-client";
import {
  clearAuthCookies,
  readAuthTokensFromCookies,
  setAuthCookies,
} from "@/lib/bff/cookies";

export const dynamic = "force-dynamic";

const ALLOWED_PROXY_ROOTS = new Set(["posts", "comments", "users", "admin", "messages"]);

function validateProxySegments(rawSegments: string[] | undefined): string[] | null {
  if (!rawSegments || rawSegments.length === 0) {
    return null;
  }

  const decodedSegments: string[] = [];
  for (const rawSegment of rawSegments) {
    let decoded: string;
    try {
      decoded = decodeURIComponent(rawSegment);
    } catch (err: unknown) {
      console.warn("Invalid URL encoding in proxy path segment:", err);
      return null;
    }

    if (
      decoded.length === 0 ||
      decoded === "." ||
      decoded === ".." ||
      decoded.includes("..") ||
      decoded.includes("/") ||
      decoded.includes("\\") ||
      decoded.toLowerCase().includes("%2e") ||
      /[\r\n\0]/.test(decoded)
    ) {
      return null;
    }

    decodedSegments.push(encodeURIComponent(decoded));
  }

  const firstSegment = rawSegments[0]?.toLowerCase() ?? "";
  if (!ALLOWED_PROXY_ROOTS.has(firstSegment)) {
    return null;
  }

  return decodedSegments;
}

function buildBackendHeaders(request: Request, accessToken?: string): Headers {
  const headers = new Headers();

  const contentType = request.headers.get("content-type");
  if (contentType) {
    headers.set("Content-Type", contentType);
  }

  const accept = request.headers.get("accept");
  headers.set("Accept", accept ?? "application/json");

  if (accessToken) {
    headers.set("Authorization", `Bearer ${accessToken}`);
  }

  return headers;
}

async function buildNextResponseFromBackend(
  backendResponse: Response,
): Promise<NextResponse> {
  const responseHeaders = new Headers();
  const contentType = backendResponse.headers.get("content-type");
  if (contentType) {
    responseHeaders.set("Content-Type", contentType);
  }

  const location = backendResponse.headers.get("location");
  if (location) {
    responseHeaders.set("Location", location);
  }

  if (
    backendResponse.status === 204 ||
    backendResponse.status === 205 ||
    backendResponse.status === 304
  ) {
    return new NextResponse(null, {
      status: backendResponse.status,
      headers: responseHeaders,
    });
  }

  const payload = await backendResponse.arrayBuffer();
  return new NextResponse(payload, {
    status: backendResponse.status,
    headers: responseHeaders,
  });
}

async function handleProxy(
  request: Request,
  context: { params: Promise<{ path: string[] }> },
): Promise<NextResponse> {
  const { path } = await context.params;
  const safeSegments = validateProxySegments(path);
  if (!safeSegments) {
    return createProblemResponse(
      {
        title: "Geçersiz API yolu.",
        status: 404,
        detail: "İstenen proxy uç noktası bulunamadı veya izin verilmiyor.",
        errorCode: "INVALID_PROXY_PATH",
      },
      404,
    );
  }

  const requestUrl = new URL(request.url);
  const backendPath = `/api/v1/${safeSegments.join("/")}${requestUrl.search}`;

  const hasBody = request.method !== "GET" && request.method !== "HEAD";
  const bodyBuffer = hasBody ? await request.arrayBuffer() : undefined;

  let { accessToken } = await readAuthTokensFromCookies();
  const { refreshToken } = await readAuthTokensFromCookies();
  let refreshedTokens: { accessToken: string; refreshToken: string } | null = null;
  let hasAttemptedRefresh = false;
  let proactiveRefreshFailed = false;

  if (!accessToken && refreshToken) {
    hasAttemptedRefresh = true;
    const proactiveRefresh = await refreshBackendTokens(refreshToken);
    if (proactiveRefresh.ok) {
      accessToken = proactiveRefresh.data.accessToken;
      refreshedTokens = {
        accessToken: proactiveRefresh.data.accessToken,
        refreshToken: proactiveRefresh.data.refreshToken,
      };
    } else if (proactiveRefresh.status === 503) {
      return createProblemResponse(proactiveRefresh.problem, 503);
    } else {
      proactiveRefreshFailed = true;
    }
  }

  const sendAttempt = async (token?: string): Promise<Response | null> => {
    return fetchBackend(backendPath, {
      method: request.method,
      headers: buildBackendHeaders(request, token),
      ...(bodyBuffer && bodyBuffer.byteLength > 0
        ? { body: bodyBuffer.slice(0) }
        : {}),
    });
  };

  let backendResponse = await sendAttempt(accessToken);
  if (!backendResponse) {
    return createProblemResponse(createServiceUnavailableProblem(), 503);
  }

  if (backendResponse.status === 401 && refreshToken && !hasAttemptedRefresh) {
    hasAttemptedRefresh = true;
    const refreshResult = await refreshBackendTokens(refreshToken);
    if (!refreshResult.ok) {
      if (refreshResult.status === 503) {
        return createProblemResponse(refreshResult.problem, 503);
      }

      const unauthorizedResponse = await buildNextResponseFromBackend(backendResponse);
      clearAuthCookies(unauthorizedResponse, request);
      return unauthorizedResponse;
    }

    refreshedTokens = {
      accessToken: refreshResult.data.accessToken,
      refreshToken: refreshResult.data.refreshToken,
    };

    backendResponse = await sendAttempt(refreshedTokens.accessToken);
    if (!backendResponse) {
      return createProblemResponse(createServiceUnavailableProblem(), 503);
    }
  }

  const response = await buildNextResponseFromBackend(backendResponse);

  if (backendResponse.status === 401) {
    if (accessToken || refreshToken) {
      clearAuthCookies(response, request);
    }
  } else if (refreshedTokens) {
    setAuthCookies(
      response,
      refreshedTokens.accessToken,
      refreshedTokens.refreshToken,
      request,
    );
  } else if (proactiveRefreshFailed) {
    clearAuthCookies(response, request);
  }

  return response;
}

export async function GET(
  request: Request,
  context: { params: Promise<{ path: string[] }> },
): Promise<NextResponse> {
  return handleProxy(request, context);
}

export async function POST(
  request: Request,
  context: { params: Promise<{ path: string[] }> },
): Promise<NextResponse> {
  return handleProxy(request, context);
}

export async function PUT(
  request: Request,
  context: { params: Promise<{ path: string[] }> },
): Promise<NextResponse> {
  return handleProxy(request, context);
}

export async function PATCH(
  request: Request,
  context: { params: Promise<{ path: string[] }> },
): Promise<NextResponse> {
  return handleProxy(request, context);
}

export async function DELETE(
  request: Request,
  context: { params: Promise<{ path: string[] }> },
): Promise<NextResponse> {
  return handleProxy(request, context);
}
