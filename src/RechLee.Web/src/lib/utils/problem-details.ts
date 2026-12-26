import type { ProblemDetails } from "@/types/api";

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

function normalizeStringRecord(
  value: unknown,
): Record<string, string[]> | undefined {
  if (!isRecord(value)) {
    return undefined;
  }

  const normalized: Record<string, string[]> = {};
  for (const [key, rawMessages] of Object.entries(value)) {
    if (Array.isArray(rawMessages)) {
      const messages = rawMessages.filter(
        (item): item is string => typeof item === "string",
      );
      if (messages.length > 0) {
        normalized[key] = messages;
      }
    } else if (typeof rawMessages === "string") {
      normalized[key] = [rawMessages];
    }
  }

  return Object.keys(normalized).length > 0 ? normalized : undefined;
}

function getOptionalString(
  source: Record<string, unknown>,
  key: string,
): string | undefined {
  const val = source[key];
  return typeof val === "string" && val.length > 0 ? val : undefined;
}

export function extractProblemDetailsFromUnknown(
  raw: unknown,
  fallbackStatus: number,
  fallbackTitle = "İstek başarısız oldu.",
  fallbackDetail = "İşlem sırasında bir hata oluştu.",
): ProblemDetails {
  if (!isRecord(raw)) {
    return {
      title: fallbackTitle,
      status: fallbackStatus,
      detail: fallbackDetail,
    };
  }

  const extensions = isRecord(raw.extensions) ? raw.extensions : undefined;

  const status = typeof raw.status === "number" ? raw.status : fallbackStatus;
  const title = getOptionalString(raw, "title") ?? fallbackTitle;
  const detail = getOptionalString(raw, "detail") ?? fallbackDetail;
  const type = getOptionalString(raw, "type");
  const instance = getOptionalString(raw, "instance");
  const traceId =
    getOptionalString(raw, "traceId") ??
    (extensions ? getOptionalString(extensions, "traceId") : undefined);
  const errorCode =
    getOptionalString(raw, "errorCode") ??
    (extensions ? getOptionalString(extensions, "errorCode") : undefined);
  const errors =
    normalizeStringRecord(raw.errors) ??
    (extensions ? normalizeStringRecord(extensions.errors) : undefined);

  return {
    ...(type ? { type } : {}),
    title,
    status,
    detail,
    ...(instance ? { instance } : {}),
    ...(traceId ? { traceId } : {}),
    ...(errorCode ? { errorCode } : {}),
    ...(errors ? { errors } : {}),
  };
}
