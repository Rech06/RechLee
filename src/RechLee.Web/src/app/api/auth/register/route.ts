import { NextResponse } from "next/server";
import {
  type BackendAuthResponse,
  createInvalidBackendResponseProblem,
  createProblemResponse,
  createServiceUnavailableProblem,
  fetchBackend,
  parseJsonSafe,
  parseProblemDetails,
} from "@/lib/bff/api-client";
import { setAuthCookies } from "@/lib/bff/cookies";

export const dynamic = "force-dynamic";

export async function POST(request: Request): Promise<NextResponse> {
  let bodyText: string;
  try {
    const parsed: unknown = await request.json();
    bodyText = JSON.stringify(parsed);
  } catch (err: unknown) {
    console.warn("Invalid JSON payload on /api/auth/register:", err);
    return createProblemResponse({
      title: "Geçersiz istek.",
      status: 400,
      detail: "Kayıt verileri geçerli JSON formatında olmalıdır.",
      errorCode: "INVALID_JSON",
    });
  }

  const backendResponse = await fetchBackend("/api/v1/auth/register", {
    method: "POST",
    headers: {
      "Content-Type": "application/json",
      Accept: "application/json",
    },
    body: bodyText,
  });

  if (!backendResponse) {
    return createProblemResponse(createServiceUnavailableProblem());
  }

  if (!backendResponse.ok) {
    const problem = await parseProblemDetails(
      backendResponse,
      "Kayıt başarısız.",
      "Hesap oluşturulurken bir hata oluştu.",
    );
    return createProblemResponse(problem);
  }

  const parsed = await parseJsonSafe<BackendAuthResponse>(backendResponse);
  if (!parsed.ok) {
    return createProblemResponse(
      createInvalidBackendResponseProblem("Kayıt yanıtı okunamadı."),
      502,
    );
  }

  const response = NextResponse.json({ user: parsed.data.user }, { status: 201 });
  setAuthCookies(
    response,
    parsed.data.accessToken,
    parsed.data.refreshToken,
    request,
  );
  return response;
}
