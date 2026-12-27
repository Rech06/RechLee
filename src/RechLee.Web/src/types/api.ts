export type MediaType = "ReelsVideo" | "Photo";

export type FeedType = "Explore" | "Following";

export interface AuthUserDto {
  id: string;
  userName: string;
  email: string;
  displayName: string;
  avatarUrl: string | null;
  roles: string[];
}

export interface SessionResponse {
  user: AuthUserDto;
}

export interface PostAuthorDto {
  id: string;
  userName: string;
  displayName: string;
  avatarUrl: string | null;
  isFollowingByMe: boolean;
}

export interface PostStatsDto {
  likeCount: number;
  commentCount: number;
  isLikedByMe: boolean;
}

export interface PostDto {
  id: string;
  mediaType: MediaType;
  mediaUrl: string;
  thumbnailUrl: string | null;
  audioUrl: string | null;
  caption: string | null;
  durationSeconds: number | null;
  createdAt: string;
  author: PostAuthorDto;
  stats: PostStatsDto;
}

export interface CursorPagedResponse<T> {
  items: T[];
  nextCursor: string | null;
  hasMore: boolean;
}

export interface CommentAuthorDto {
  id: string;
  userName: string;
  displayName: string;
  avatarUrl: string | null;
}

export interface CommentReplyDto {
  id: string;
  postId: string;
  parentCommentId: string;
  content: string;
  createdAt: string;
  author: CommentAuthorDto;
}

export interface CommentDto {
  id: string;
  postId: string;
  content: string;
  createdAt: string;
  author: CommentAuthorDto;
  replies: CommentReplyDto[];
}

export interface UserProfileDto {
  id: string;
  userName: string;
  displayName: string;
  bio: string | null;
  avatarUrl: string | null;
  followerCount: number;
  followingCount: number;
  postCount: number;
  isFollowingByMe: boolean;
  createdAt: string;
}

export interface UserSummaryDto {
  id: string;
  userName: string;
  displayName: string;
  avatarUrl: string | null;
  isFollowingByMe: boolean;
}

export interface LikeStatusDto {
  postId: string;
  isLiked: boolean;
  likeCount: number;
}

export interface FollowStatusDto {
  targetUserId: string;
  isFollowing: boolean;
  followerCount: number;
}

export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  instance?: string;
  traceId?: string;
  errorCode?: string;
  errors?: Record<string, string[]>;
}

export interface LoginPayload {
  emailOrUserName: string;
  password: string;
}

export interface RegisterPayload {
  userName: string;
  email: string;
  displayName: string;
  password: string;
}

export interface UpdateProfilePayload {
  userName: string;
  displayName: string;
  bio: string | null;
}

export interface CreateCommentPayload {
  content: string;
  parentCommentId?: string | null;
}

export interface MessageParticipantDto {
  id: string;
  userName: string;
  displayName: string;
  avatarUrl: string | null;
}

export interface ConversationDto {
  id: string;
  otherUser: MessageParticipantDto;
  lastMessageAt: string | null;
  lastMessagePreview: string | null;
  unreadCount: number;
  createdAt: string;
}

export interface MessageDto {
  id: string;
  conversationId: string;
  senderId: string;
  recipientId: string;
  content: string;
  isRead: boolean;
  readAt: string | null;
  createdAt: string;
}

export interface SendMessagePayload {
  recipientId: string;
  content: string;
}

export interface MarkConversationReadResponseDto {
  conversationId: string;
  markedCount: number;
  readAt: string;
}

export interface UnreadMessagesCountDto {
  unreadCount: number;
}

export type CallType = "audio" | "video";

export interface MessagesReadNotificationDto {
  conversationId: string;
  readerUserId: string;
  readAt: string;
}

export interface CallCallerDto {
  id: string;
  userName: string;
  displayName: string;
  avatarUrl: string | null;
}

export interface IncomingCallDto {
  callId: string;
  caller: CallCallerDto;
  callType: CallType;
  startedAt: string;
}

export interface StartCallResultDto {
  callId: string;
  recipientId: string;
  callType: CallType;
}

export interface CallAcceptedDto {
  callId: string;
  acceptedByUserId: string;
}

export interface CallRejectedDto {
  callId: string;
  reason: string;
}

export interface CallEndedDto {
  callId: string;
  endedByUserId: string;
}

export interface WebRtcSdpDto {
  callId: string;
  fromUserId: string;
  sdp: string;
}

export interface WebRtcIceCandidateDto {
  callId: string;
  fromUserId: string;
  candidate: string;
}
