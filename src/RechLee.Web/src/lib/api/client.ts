import { extractProblemDetailsFromUnknown } from "@/lib/utils/problem-details";
import type {
  AuthUserDto,
  CommentDto,
  ConversationDto,
  CreateCommentPayload,
  CursorPagedResponse,
  FeedType,
  FollowStatusDto,
  LikeStatusDto,
  LoginPayload,
  MarkConversationReadResponseDto,
  MediaType,
  MessageDto,
  PostDto,
  ProblemDetails,
  RegisterPayload,
  SendMessagePayload,
  SessionResponse,
  UnreadMessagesCountDto,
  UpdateProfilePayload,
  UserProfileDto,
  UserSummaryDto,
} from "@/types/api";

export class ApiError extends Error {
  public readonly status: number;
  public readonly problem: ProblemDetails;

  constructor(problem: ProblemDetails, status: number) {
    super(problem.detail ?? problem.title ?? "İşlem sırasında bir hata oluştu.");
    this.name = "ApiError";
    this.status = status;
    this.problem = problem;
  }
}

export function getFieldError(
  errors: Record<string, string[]> | undefined,
  fieldName: string,
): string | undefined {
  if (!errors) {
    return undefined;
  }

  const normalizedTarget = fieldName.toLowerCase();
  for (const [key, messages] of Object.entries(errors)) {
    if (key.toLowerCase() === normalizedTarget && messages.length > 0) {
      return messages[0];
    }
  }

  return undefined;
}

export function getErrorMessage(error: unknown, fallback = "Bir hata oluştu."): string {
  if (error instanceof ApiError) {
    return error.problem.detail ?? error.problem.title ?? fallback;
  }
  if (error instanceof Error && error.message.trim().length > 0) {
    return error.message;
  }
  return fallback;
}

async function parseClientError(response: Response): Promise<ApiError> {
  const rawText = await response.text().catch((err: unknown) => {
    console.warn("Failed to read response error body:", err);
    return "";
  });

  if (rawText.trim().length === 0) {
    return new ApiError(
      {
        title: "İstek başarısız.",
        status: response.status,
        detail:
          response.status === 401
            ? "Bu işlem için oturum açmanız gerekiyor."
            : "Sunucu yanıtı alınamadı.",
      },
      response.status,
    );
  }

  try {
    const parsed: unknown = JSON.parse(rawText);
    const problem = extractProblemDetailsFromUnknown(
      parsed,
      response.status,
      "İstek başarısız.",
      "İşlem tamamlanamadı.",
    );
    return new ApiError(problem, response.status);
  } catch (err: unknown) {
    console.warn("Client failed to parse error JSON:", err);
    return new ApiError(
      {
        title: "İstek başarısız.",
        status: response.status,
        detail: "Sunucu beklenmeyen bir yanıt döndürdü.",
      },
      response.status,
    );
  }
}

async function requestJson<T>(input: string, init?: RequestInit): Promise<T> {
  const headers = new Headers(init?.headers);
  if (init?.body && !(init.body instanceof FormData) && !headers.has("Content-Type")) {
    headers.set("Content-Type", "application/json");
  }
  if (!headers.has("Accept")) {
    headers.set("Accept", "application/json");
  }

  const response = await fetch(input, {
    ...init,
    headers,
    credentials: "same-origin",
  });

  if (!response.ok) {
    throw await parseClientError(response);
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return (await response.json()) as T;
}

export const authApi = {
  async me(): Promise<AuthUserDto | null> {
    const response = await fetch("/api/auth/me", {
      method: "GET",
      credentials: "same-origin",
      headers: { Accept: "application/json" },
    });

    if (response.status === 401) {
      return null;
    }

    if (!response.ok) {
      throw await parseClientError(response);
    }

    const data = (await response.json()) as SessionResponse;
    return data.user;
  },

  async login(payload: LoginPayload): Promise<AuthUserDto> {
    const data = await requestJson<SessionResponse>("/api/auth/login", {
      method: "POST",
      body: JSON.stringify(payload),
    });
    return data.user;
  },

  async register(payload: RegisterPayload): Promise<AuthUserDto> {
    const data = await requestJson<SessionResponse>("/api/auth/register", {
      method: "POST",
      body: JSON.stringify(payload),
    });
    return data.user;
  },

  async logout(): Promise<void> {
    await requestJson<void>("/api/auth/logout", {
      method: "POST",
    });
  },
};

export const postsApi = {
  async getFeed(params: {
    feed?: FeedType;
    q?: string;
    mediaType?: MediaType;
    cursor?: string | null;
    limit?: number;
  }): Promise<CursorPagedResponse<PostDto>> {
    const query = new URLSearchParams();
    if (params.feed) {
      query.set("feed", params.feed);
    }
    if (params.q && params.q.trim().length > 0) {
      query.set("q", params.q.trim());
    }
    if (params.mediaType) {
      query.set("mediaType", params.mediaType);
    }
    if (params.cursor) {
      query.set("cursor", params.cursor);
    }
    if (params.limit) {
      query.set("limit", String(params.limit));
    }

    const qs = query.toString();
    return requestJson<CursorPagedResponse<PostDto>>(
      `/api/proxy/posts${qs ? `?${qs}` : ""}`,
    );
  },

  async getById(postId: string): Promise<PostDto> {
    return requestJson<PostDto>(`/api/proxy/posts/${encodeURIComponent(postId)}`);
  },

  async create(formData: FormData): Promise<PostDto> {
    return requestJson<PostDto>("/api/proxy/posts", {
      method: "POST",
      body: formData,
    });
  },

  async remove(postId: string): Promise<void> {
    await requestJson<void>(`/api/proxy/posts/${encodeURIComponent(postId)}`, {
      method: "DELETE",
    });
  },

  async like(postId: string): Promise<LikeStatusDto> {
    return requestJson<LikeStatusDto>(
      `/api/proxy/posts/${encodeURIComponent(postId)}/likes`,
      { method: "POST" },
    );
  },

  async unlike(postId: string): Promise<LikeStatusDto> {
    return requestJson<LikeStatusDto>(
      `/api/proxy/posts/${encodeURIComponent(postId)}/likes`,
      { method: "DELETE" },
    );
  },
};

export const commentsApi = {
  async list(
    postId: string,
    cursor?: string | null,
    limit = 20,
  ): Promise<CursorPagedResponse<CommentDto>> {
    const query = new URLSearchParams({ limit: String(limit) });
    if (cursor) {
      query.set("cursor", cursor);
    }
    return requestJson<CursorPagedResponse<CommentDto>>(
      `/api/proxy/posts/${encodeURIComponent(postId)}/comments?${query.toString()}`,
    );
  },

  async create(postId: string, payload: CreateCommentPayload): Promise<CommentDto> {
    return requestJson<CommentDto>(
      `/api/proxy/posts/${encodeURIComponent(postId)}/comments`,
      {
        method: "POST",
        body: JSON.stringify(payload),
      },
    );
  },

  async remove(commentId: string): Promise<void> {
    await requestJson<void>(`/api/proxy/comments/${encodeURIComponent(commentId)}`, {
      method: "DELETE",
    });
  },
};

export const usersApi = {
  async search(
    q: string,
    cursor?: string | null,
    limit = 20,
  ): Promise<CursorPagedResponse<UserSummaryDto>> {
    const query = new URLSearchParams({ limit: String(limit) });
    if (q.trim().length > 0) {
      query.set("q", q.trim());
    }
    if (cursor) {
      query.set("cursor", cursor);
    }
    return requestJson<CursorPagedResponse<UserSummaryDto>>(
      `/api/proxy/users/search?${query.toString()}`,
    );
  },

  async getByUsername(username: string): Promise<UserProfileDto> {
    return requestJson<UserProfileDto>(
      `/api/proxy/users/${encodeURIComponent(username)}`,
    );
  },

  async getPosts(
    username: string,
    params?: { mediaType?: MediaType; cursor?: string | null; limit?: number },
  ): Promise<CursorPagedResponse<PostDto>> {
    const query = new URLSearchParams();
    if (params?.mediaType) {
      query.set("mediaType", params.mediaType);
    }
    if (params?.cursor) {
      query.set("cursor", params.cursor);
    }
    if (params?.limit) {
      query.set("limit", String(params.limit));
    }
    const qs = query.toString();
    return requestJson<CursorPagedResponse<PostDto>>(
      `/api/proxy/users/${encodeURIComponent(username)}/posts${qs ? `?${qs}` : ""}`,
    );
  },

  async getFollowers(
    username: string,
    cursor?: string | null,
    limit = 20,
  ): Promise<CursorPagedResponse<UserSummaryDto>> {
    const query = new URLSearchParams({ limit: String(limit) });
    if (cursor) {
      query.set("cursor", cursor);
    }
    return requestJson<CursorPagedResponse<UserSummaryDto>>(
      `/api/proxy/users/${encodeURIComponent(username)}/followers?${query.toString()}`,
    );
  },

  async getFollowing(
    username: string,
    cursor?: string | null,
    limit = 20,
  ): Promise<CursorPagedResponse<UserSummaryDto>> {
    const query = new URLSearchParams({ limit: String(limit) });
    if (cursor) {
      query.set("cursor", cursor);
    }
    return requestJson<CursorPagedResponse<UserSummaryDto>>(
      `/api/proxy/users/${encodeURIComponent(username)}/following?${query.toString()}`,
    );
  },

  async updateProfile(payload: UpdateProfilePayload): Promise<UserProfileDto> {
    return requestJson<UserProfileDto>("/api/proxy/users/me", {
      method: "PUT",
      body: JSON.stringify(payload),
    });
  },

  async updateAvatar(file: File): Promise<UserProfileDto> {
    const formData = new FormData();
    formData.append("file", file);
    return requestJson<UserProfileDto>("/api/proxy/users/me/avatar", {
      method: "PUT",
      body: formData,
    });
  },

  async follow(userId: string): Promise<FollowStatusDto> {
    return requestJson<FollowStatusDto>(
      `/api/proxy/users/${encodeURIComponent(userId)}/follow`,
      { method: "POST" },
    );
  },

  async unfollow(userId: string): Promise<FollowStatusDto> {
    return requestJson<FollowStatusDto>(
      `/api/proxy/users/${encodeURIComponent(userId)}/follow`,
      { method: "DELETE" },
    );
  },
};

export const messagesApi = {
  async getConversations(
    cursor?: string | null,
    limit = 20,
  ): Promise<CursorPagedResponse<ConversationDto>> {
    const query = new URLSearchParams({ limit: String(limit) });
    if (cursor) {
      query.set("cursor", cursor);
    }
    return requestJson<CursorPagedResponse<ConversationDto>>(
      `/api/proxy/messages/conversations?${query.toString()}`,
    );
  },

  async getUnreadCount(): Promise<UnreadMessagesCountDto> {
    return requestJson<UnreadMessagesCountDto>("/api/proxy/messages/unread-count");
  },

  async getWithUser(
    otherUserId: string,
    cursor?: string | null,
    limit = 30,
  ): Promise<CursorPagedResponse<MessageDto>> {
    const query = new URLSearchParams({ limit: String(limit) });
    if (cursor) {
      query.set("cursor", cursor);
    }
    return requestJson<CursorPagedResponse<MessageDto>>(
      `/api/proxy/messages/with/${encodeURIComponent(otherUserId)}?${query.toString()}`,
    );
  },

  async getConversationMessages(
    conversationId: string,
    cursor?: string | null,
    limit = 30,
  ): Promise<CursorPagedResponse<MessageDto>> {
    const query = new URLSearchParams({ limit: String(limit) });
    if (cursor) {
      query.set("cursor", cursor);
    }
    return requestJson<CursorPagedResponse<MessageDto>>(
      `/api/proxy/messages/conversations/${encodeURIComponent(conversationId)}/messages?${query.toString()}`,
    );
  },

  async send(payload: SendMessagePayload): Promise<MessageDto> {
    return requestJson<MessageDto>("/api/proxy/messages", {
      method: "POST",
      body: JSON.stringify(payload),
    });
  },

  async markRead(conversationId: string): Promise<MarkConversationReadResponseDto> {
    return requestJson<MarkConversationReadResponseDto>(
      `/api/proxy/messages/conversations/${encodeURIComponent(conversationId)}/read`,
      { method: "POST" },
    );
  },
};

export const MESSAGES_UPDATED_EVENT = "rechlee:messages-updated";

export function dispatchMessagesUpdatedEvent(): void {
  if (typeof window !== "undefined") {
    window.dispatchEvent(new CustomEvent(MESSAGES_UPDATED_EVENT));
  }
}
