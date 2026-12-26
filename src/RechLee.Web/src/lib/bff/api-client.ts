import { NextResponse } from "next/server";
import { extractProblemDetailsFromUnknown } from "@/lib/utils/problem-details";
import type { AuthUserDto, ProblemDetails } from "@/types/api";

export interface BackendAuthResponse {
  accessToken: string;
  refreshToken: string;
  expiresAt: string;
  user: AuthUserDto;
}

export type RefreshResult =
  | { ok: true; data: BackendAuthResponse }
  | { ok: false; status: number; problem: ProblemDetails };

const DEFAULT_API_BASE_URL = "http://localhost:5103";

// Aynı anda gelen birden fazla BFF isteğinin aynı Refresh Token'ı eşzamanlı
// kullanarak backend token-aile iptalini tetiklemesini önleyen uçuş içi havuz.
const inFlightRefreshes = new Map<string, Promise<RefreshResult>>();

export function getApiBaseUrl(): string {
  const configured = process.env.RECHLEE_API_BASE_URL?.trim();
  const baseUrl =
    configured && configured.length > 0 ? configured : DEFAULT_API_BASE_URL;
  return baseUrl.replace(/\/+$/, "");
}

export async function parseJsonSafe<T>(
  response: Response,
): Promise<{ ok: true; data: T } | { ok: false }> {
  try {
    const data = (await response.json()) as T;
    return { ok: true, data };
  } catch (err: unknown) {
    console.error("Failed to parse JSON response from backend:", err);
    return { ok: false };
  }
}

export async function parseProblemDetails(
  response: Response,
  fallbackTitle = "Sunucu yanıtı işlenemedi.",
  fallbackDetail = "Beklenmeyen bir hata oluştu.",
): Promise<ProblemDetails> {
  const rawText = await response.text().catch((err: unknown) => {
    console.error("Failed to read backend error response body:", err);
    return "";
  });

  if (rawText.trim().length === 0) {
    return {
      title: fallbackTitle,
      status: response.status,
      detail: fallbackDetail,
    };
  }

  try {
    const parsed: unknown = JSON.parse(rawText);
    return extractProblemDetailsFromUnknown(
      parsed,
      response.status,
      fallbackTitle,
      fallbackDetail,
    );
  } catch (err: unknown) {
    console.warn("Backend error response is not valid JSON:", err);
    return {
      title: fallbackTitle,
      status: response.status,
      detail: fallbackDetail,
    };
  }
}

export function createProblemResponse(
  problem: ProblemDetails,
  statusOverride?: number,
): NextResponse {
  const status = statusOverride ?? problem.status ?? 500;
  return NextResponse.json(
    {
      ...problem,
      status,
    },
    {
      status,
      headers: {
        "Content-Type": "application/problem+json",
      },
    },
  );
}

export function createServiceUnavailableProblem(
  detail = "RechLee API sunucusuna şu anda ulaşılamıyor. Lütfen daha sonra tekrar deneyiniz.",
): ProblemDetails {
  return {
    title: "Servis kullanılamıyor.",
    status: 503,
    detail,
    errorCode: "BACKEND_UNAVAILABLE",
  };
}

export function createInvalidBackendResponseProblem(
  detail = "Sunucudan geçersiz JSON yanıtı alındı.",
): ProblemDetails {
  return {
    title: "Geçersiz sunucu yanıtı.",
    status: 502,
    detail,
    errorCode: "INVALID_BACKEND_RESPONSE",
  };
}

export async function fetchBackend(
  pathWithLeadingSlash: string,
  init?: RequestInit,
): Promise<Response | null> {
  const url = `${getApiBaseUrl()}${pathWithLeadingSlash}`;
  try {
    return await fetch(url, {
      ...init,
      cache: "no-store",
    });
  } catch (err: unknown) {
    console.error(`Backend request failed for ${pathWithLeadingSlash}:`, err);
    return null;
  }
}

export async function refreshBackendTokens(
  refreshToken: string,
): Promise<RefreshResult> {
  const normalizedToken = refreshToken.trim();
  const existingFlight = inFlightRefreshes.get(normalizedToken);
  if (existingFlight) {
    return existingFlight;
  }

  const refreshPromise = (async (): Promise<RefreshResult> => {
    const response = await fetchBackend("/api/v1/auth/refresh", {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        Accept: "application/json",
      },
      body: JSON.stringify({ refreshToken: normalizedToken }),
    });

    if (!response) {
      return {
        ok: false,
        status: 503,
        problem: createServiceUnavailableProblem(),
      };
    }

    if (!response.ok) {
      const problem = await parseProblemDetails(
        response,
        "Oturum yenilenemedi.",
        "Oturumunuz sona ermiş. Lütfen yeniden giriş yapınız.",
      );
      return {
        ok: false,
        status: response.status,
        problem,
      };
    }

    const parsed = await parseJsonSafe<BackendAuthResponse>(response);
    if (!parsed.ok) {
      return {
        ok: false,
        status: 502,
        problem: createInvalidBackendResponseProblem(
          "Kimlik doğrulama yanıtı okunamadı.",
        ),
      };
    }

    return {
      ok: true,
      data: parsed.data,
    };
  })();

  inFlightRefreshes.set(normalizedToken, refreshPromise);
  try {
    return await refreshPromise;
  } finally {
    inFlightRefreshes.delete(normalizedToken);
  }
}
