import { NextResponse } from "next/server";
import {
  createProblemResponse,
  createServiceUnavailableProblem,
  fetchBackend,
} from "@/lib/bff/api-client";

export const dynamic = "force-dynamic";

const ALLOWED_BUCKETS = new Set(["videos", "photos", "thumbnails", "avatars", "audios"]);
const SAFE_MEDIA_FILE_REGEX = /^[a-fA-F0-9]{32}\.(mp4|webm|jpg|jpeg|png|webp|mp3|wav|m4a)$/;

const PASSTHROUGH_RESPONSE_HEADERS = [
  "content-type",
  "content-length",
  "content-range",
  "accept-ranges",
  "etag",
  "last-modified",
  "cache-control",
];

export async function GET(
  request: Request,
  context: { params: Promise<{ bucket: string; fileName: string }> },
): Promise<NextResponse> {
  const { bucket, fileName } = await context.params;
  const normalizedBucket = bucket.trim().toLowerCase();
  const normalizedFileName = fileName.trim();

  if (
    !ALLOWED_BUCKETS.has(normalizedBucket) ||
    !SAFE_MEDIA_FILE_REGEX.test(normalizedFileName)
  ) {
    return createProblemResponse(
      {
        title: "Medya bulunamadı.",
        status: 404,
        detail: "İstenen medya dosyası geçersiz veya bulunamadı.",
        errorCode: "MEDIA_NOT_FOUND",
      },
      404,
    );
  }

  const forwardHeaders = new Headers();
  const rangeHeader = request.headers.get("range");
  if (rangeHeader) {
    forwardHeaders.set("Range", rangeHeader);
  }

  const ifRangeHeader = request.headers.get("if-range");
  if (ifRangeHeader) {
    forwardHeaders.set("If-Range", ifRangeHeader);
  }

  const ifNoneMatch = request.headers.get("if-none-match");
  if (ifNoneMatch) {
    forwardHeaders.set("If-None-Match", ifNoneMatch);
  }

  const ifModifiedSince = request.headers.get("if-modified-since");
  if (ifModifiedSince) {
    forwardHeaders.set("If-Modified-Since", ifModifiedSince);
  }

  const backendResponse = await fetchBackend(
    `/api/v1/media/${normalizedBucket}/${normalizedFileName}`,
    {
      method: "GET",
      headers: forwardHeaders,
    },
  );

  if (!backendResponse) {
    return createProblemResponse(createServiceUnavailableProblem(), 503);
  }

  const responseHeaders = new Headers();
  for (const headerName of PASSTHROUGH_RESPONSE_HEADERS) {
    const value = backendResponse.headers.get(headerName);
    if (value) {
      responseHeaders.set(headerName, value);
    }
  }
  responseHeaders.set("X-Content-Type-Options", "nosniff");

  if (backendResponse.status === 304 || backendResponse.status === 204) {
    return new NextResponse(null, {
      status: backendResponse.status,
      headers: responseHeaders,
    });
  }

  return new NextResponse(backendResponse.body, {
    status: backendResponse.status,
    headers: responseHeaders,
  });
}
