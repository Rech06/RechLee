"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import {
  Suspense,
  useCallback,
  useEffect,
  useRef,
  useState,
  type FormEvent,
  type KeyboardEvent,
} from "react";
import { AppShell } from "@/components/layout/AppShell";
import { useAuth } from "@/components/providers/AuthProvider";
import { useRealtime } from "@/components/providers/RealtimeProvider";
import { useToast } from "@/components/providers/ToastProvider";
import { Avatar } from "@/components/ui/Avatar";
import {
  ApiError,
  dispatchMessagesUpdatedEvent,
  getErrorMessage,
  getFieldError,
  messagesApi,
  usersApi,
} from "@/lib/api/client";
import { formatMessageTime, formatRelativeTime } from "@/lib/utils/format";
import {
  getDesktopNotificationPermission,
  requestDesktopNotificationPermission,
  type DesktopNotificationPermission,
} from "@/lib/utils/notifications";
import type {
  ConversationDto,
  MessageDto,
  MessageParticipantDto,
  MessagesReadNotificationDto,
  UserSummaryDto,
} from "@/types/api";

export const dynamic = "force-dynamic";

const MAX_MESSAGE_LENGTH = 2000;
const DM_POLL_DISCONNECTED_MS = 4500;
const DM_POLL_CONNECTED_BACKUP_MS = 20000;

function mergeMessagesChronologically(
  existing: MessageDto[],
  incoming: MessageDto[],
): MessageDto[] {
  const byId = new Map<string, MessageDto>();
  for (const item of existing) {
    byId.set(item.id, item);
  }
  for (const item of incoming) {
    byId.set(item.id, item);
  }

  return Array.from(byId.values()).sort((a, b) => {
    const timeDiff = Date.parse(a.createdAt) - Date.parse(b.createdAt);
    if (timeDiff !== 0) {
      return timeDiff;
    }
    return a.id.localeCompare(b.id);
  });
}

function mergeTopConversations(
  existing: ConversationDto[],
  latestTopPage: ConversationDto[],
): ConversationDto[] {
  const latestMap = new Map(latestTopPage.map((conv) => [conv.id, conv]));
  const remaining = existing.filter((conv) => !latestMap.has(conv.id));
  return [...latestTopPage, ...remaining];
}

function upsertConversationFromMessage(
  list: ConversationDto[],
  peer: MessageParticipantDto,
  message: MessageDto,
): ConversationDto[] {
  const existing = list.find(
    (item) => item.id === message.conversationId || item.otherUser.id === peer.id,
  );

  const preview =
    message.content.length > 120
      ? `${message.content.slice(0, 117)}...`
      : message.content;

  const updated: ConversationDto = existing
    ? {
        ...existing,
        id: message.conversationId,
        lastMessageAt: message.createdAt,
        lastMessagePreview: preview,
      }
    : {
        id: message.conversationId,
        otherUser: peer,
        lastMessageAt: message.createdAt,
        lastMessagePreview: preview,
        unreadCount: 0,
        createdAt: message.createdAt,
      };

  const others = list.filter(
    (item) => item.id !== message.conversationId && item.otherUser.id !== peer.id,
  );
  return [updated, ...others];
}

function MessagesContent() {
  const searchParams = useSearchParams();
  const queryUsername = searchParams.get("username")?.trim() ?? "";
  const queryUserId = searchParams.get("userId")?.trim() ?? "";

  const { user, isLoading: isAuthLoading } = useAuth();
  const {
    connectionStatus,
    incomingCall,
    activeCall,
    startCall,
    subscribeMessageReceived,
    subscribeMessagesRead,
  } = useRealtime();
  const { showToast } = useToast();

  const [notificationPermission, setNotificationPermission] =
    useState<DesktopNotificationPermission>("unsupported");

  const [conversations, setConversations] = useState<ConversationDto[]>([]);
  const [conversationsNextCursor, setConversationsNextCursor] = useState<string | null>(
    null,
  );
  const [conversationsHasMore, setConversationsHasMore] = useState(false);
  const [isConversationsLoading, setIsConversationsLoading] = useState(true);
  const [isLoadingMoreConversations, setIsLoadingMoreConversations] = useState(false);
  const [conversationsError, setConversationsError] = useState<string | null>(null);

  const [userSearchQuery, setUserSearchQuery] = useState("");
  const [debouncedUserQuery, setDebouncedUserQuery] = useState("");
  const [searchedUsers, setSearchedUsers] = useState<UserSummaryDto[]>([]);
  const [isSearchingUsers, setIsSearchingUsers] = useState(false);
  const [userSearchError, setUserSearchError] = useState<string | null>(null);

  const [activeConversationId, setActiveConversationId] = useState<string | null>(null);
  const [activePeer, setActivePeer] = useState<MessageParticipantDto | null>(null);
  const [messages, setMessages] = useState<MessageDto[]>([]);
  const [olderCursor, setOlderCursor] = useState<string | null>(null);
  const [hasOlderMessages, setHasOlderMessages] = useState(false);
  const [isMessagesLoading, setIsMessagesLoading] = useState(false);
  const [isLoadingOlderMessages, setIsLoadingOlderMessages] = useState(false);
  const [messagesError, setMessagesError] = useState<string | null>(null);

  const [draft, setDraft] = useState("");
  const [isSending, setIsSending] = useState(false);
  const [sendError, setSendError] = useState<string | null>(null);

  const messagesViewportRef = useRef<HTMLDivElement | null>(null);
  const messagesEndRef = useRef<HTMLDivElement | null>(null);
  const activeThreadRequestRef = useRef(0);
  const markingReadIdsRef = useRef<Set<string>>(new Set());
  const handledDeepLinkKeyRef = useRef<string | null>(null);
  const shouldScrollBottomRef = useRef(false);
  const activeConversationIdRef = useRef<string | null>(activeConversationId);
  const activePeerRef = useRef<MessageParticipantDto | null>(activePeer);
  const messagesRef = useRef<MessageDto[]>(messages);
  const conversationsRef = useRef<ConversationDto[]>(conversations);

  useEffect(() => {
    setNotificationPermission(getDesktopNotificationPermission());
  }, []);

  useEffect(() => {
    activeConversationIdRef.current = activeConversationId;
  }, [activeConversationId]);

  useEffect(() => {
    activePeerRef.current = activePeer;
  }, [activePeer]);

  useEffect(() => {
    messagesRef.current = messages;
  }, [messages]);

  useEffect(() => {
    conversationsRef.current = conversations;
  }, [conversations]);

  const scrollToBottom = useCallback(() => {
    requestAnimationFrame(() => {
      messagesEndRef.current?.scrollIntoView({ behavior: "auto", block: "end" });
    });
  }, []);

  useEffect(() => {
    if (shouldScrollBottomRef.current) {
      shouldScrollBottomRef.current = false;
      scrollToBottom();
    }
  }, [messages, scrollToBottom]);

  useEffect(() => {
    const timer = setTimeout(() => {
      setDebouncedUserQuery(userSearchQuery.trim());
    }, 300);
    return () => clearTimeout(timer);
  }, [userSearchQuery]);

  const markConversationRead = useCallback(
    async (conversationId: string) => {
      if (!user || markingReadIdsRef.current.has(conversationId)) {
        return;
      }

      markingReadIdsRef.current.add(conversationId);
      try {
        const result = await messagesApi.markRead(conversationId);
        setConversations((prev) =>
          prev.map((conv) =>
            conv.id === conversationId ? { ...conv, unreadCount: 0 } : conv,
          ),
        );
        setMessages((prev) =>
          prev.map((msg) =>
            msg.conversationId === conversationId &&
            msg.recipientId === user.id &&
            !msg.isRead
              ? { ...msg, isRead: true, readAt: result.readAt }
              : msg,
          ),
        );
        dispatchMessagesUpdatedEvent();
      } catch (err: unknown) {
        console.debug("Conversation markRead skipped:", err);
      } finally {
        markingReadIdsRef.current.delete(conversationId);
      }
    },
    [user],
  );

  const loadConversations = useCallback(async () => {
    if (!user) {
      return;
    }

    setIsConversationsLoading(true);
    setConversationsError(null);
    try {
      const page = await messagesApi.getConversations(null, 20);
      setConversations(page.items);
      setConversationsNextCursor(page.nextCursor);
      setConversationsHasMore(page.hasMore);
    } catch (err: unknown) {
      setConversationsError(getErrorMessage(err, "Sohbetler yüklenemedi."));
    } finally {
      setIsConversationsLoading(false);
    }
  }, [user]);

  useEffect(() => {
    if (isAuthLoading || !user) {
      return;
    }
    void loadConversations();
  }, [isAuthLoading, loadConversations, user]);

  useEffect(() => {
    if (!user || debouncedUserQuery.length === 0) {
      setSearchedUsers([]);
      setUserSearchError(null);
      setIsSearchingUsers(false);
      return;
    }

    let cancelled = false;
    setIsSearchingUsers(true);
    setUserSearchError(null);

    usersApi
      .search(debouncedUserQuery, null, 10)
      .then((page) => {
        if (cancelled) {
          return;
        }
        setSearchedUsers(page.items.filter((account) => account.id !== user.id));
      })
      .catch((err: unknown) => {
        if (cancelled) {
          return;
        }
        setUserSearchError(getErrorMessage(err, "Kullanıcı araması başarısız oldu."));
      })
      .finally(() => {
        if (!cancelled) {
          setIsSearchingUsers(false);
        }
      });

    return () => {
      cancelled = true;
    };
  }, [debouncedUserQuery, user]);

  const openConversation = useCallback(
    async (conv: ConversationDto) => {
      const requestId = ++activeThreadRequestRef.current;

      setActiveConversationId(conv.id);
      setActivePeer(conv.otherUser);
      setMessages([]);
      setOlderCursor(null);
      setHasOlderMessages(false);
      setMessagesError(null);
      setSendError(null);
      setIsMessagesLoading(true);

      try {
        const page = await messagesApi.getConversationMessages(conv.id, null, 30);
        if (activeThreadRequestRef.current !== requestId) {
          return;
        }

        const sorted = mergeMessagesChronologically([], page.items);
        setMessages(sorted);
        setOlderCursor(page.nextCursor);
        setHasOlderMessages(page.hasMore);
        shouldScrollBottomRef.current = true;

        const hasUnreadIncoming =
          conv.unreadCount > 0 ||
          sorted.some((msg) => user && msg.recipientId === user.id && !msg.isRead);
        if (hasUnreadIncoming) {
          void markConversationRead(conv.id);
        }
      } catch (err: unknown) {
        if (activeThreadRequestRef.current !== requestId) {
          return;
        }
        setMessagesError(getErrorMessage(err, "Mesaj geçmişi yüklenemedi."));
      } finally {
        if (activeThreadRequestRef.current === requestId) {
          setIsMessagesLoading(false);
        }
      }
    },
    [markConversationRead, user],
  );

  const openChatWithPeer = useCallback(
    async (peer: MessageParticipantDto) => {
      if (!user) {
        return;
      }
      if (peer.id === user.id) {
        showToast("Kendine mesaj gönderemezsin.", "warning");
        return;
      }

      const existingConv = conversations.find((conv) => conv.otherUser.id === peer.id);
      if (existingConv) {
        void openConversation(existingConv);
        return;
      }

      const requestId = ++activeThreadRequestRef.current;
      setActiveConversationId(null);
      setActivePeer(peer);
      setMessages([]);
      setOlderCursor(null);
      setHasOlderMessages(false);
      setMessagesError(null);
      setSendError(null);
      setIsMessagesLoading(true);

      try {
        const page = await messagesApi.getWithUser(peer.id, null, 30);
        if (activeThreadRequestRef.current !== requestId) {
          return;
        }

        const sorted = mergeMessagesChronologically([], page.items);
        const resolvedConvId = sorted[0]?.conversationId ?? null;
        setActiveConversationId(resolvedConvId);
        setMessages(sorted);
        setOlderCursor(page.nextCursor);
        setHasOlderMessages(page.hasMore);
        shouldScrollBottomRef.current = true;

        if (
          resolvedConvId &&
          sorted.some((msg) => msg.recipientId === user.id && !msg.isRead)
        ) {
          void markConversationRead(resolvedConvId);
        }
      } catch (err: unknown) {
        if (activeThreadRequestRef.current !== requestId) {
          return;
        }
        setMessagesError(getErrorMessage(err, "Sohbet geçmişi yüklenemedi."));
      } finally {
        if (activeThreadRequestRef.current === requestId) {
          setIsMessagesLoading(false);
        }
      }
    },
    [conversations, markConversationRead, openConversation, showToast, user],
  );

  // ?username= veya ?userId= ile derin bağlantı açma
  useEffect(() => {
    if (isAuthLoading || !user) {
      return;
    }

    if (!queryUsername && !queryUserId) {
      return;
    }

    if (queryUserId && !queryUsername && isConversationsLoading) {
      return;
    }

    const deepLinkKey = `${user.id}|${queryUsername}|${queryUserId}`;
    if (handledDeepLinkKeyRef.current === deepLinkKey) {
      return;
    }
    handledDeepLinkKeyRef.current = deepLinkKey;

    const resolveDeepLink = async () => {
      if (queryUsername) {
        if (queryUsername.toLowerCase() === user.userName.toLowerCase()) {
          showToast("Kendine mesaj gönderemezsin.", "warning");
          return;
        }
        try {
          const profile = await usersApi.getByUsername(queryUsername);
          await openChatWithPeer({
            id: profile.id,
            userName: profile.userName,
            displayName: profile.displayName,
            avatarUrl: profile.avatarUrl,
          });
        } catch (err: unknown) {
          showToast(getErrorMessage(err, "Hedef kullanıcı bulunamadı."), "danger");
        }
        return;
      }

      if (queryUserId) {
        if (queryUserId === user.id) {
          showToast("Kendine mesaj gönderemezsin.", "warning");
          return;
        }

        const matchedConv = conversations.find((c) => c.otherUser.id === queryUserId);
        if (matchedConv) {
          await openConversation(matchedConv);
          return;
        }

        await openChatWithPeer({
          id: queryUserId,
          userName: "kullanici",
          displayName: "Kullanıcı",
          avatarUrl: null,
        });
      }
    };

    void resolveDeepLink();
  }, [
    conversations,
    isAuthLoading,
    isConversationsLoading,
    openChatWithPeer,
    openConversation,
    queryUserId,
    queryUsername,
    showToast,
    user,
  ]);

  // SignalR gerçek zamanlı mesaj ve okundu bildirimleri
  useEffect(() => {
    if (isAuthLoading || !user) {
      return;
    }

    const unsubscribeMsg = subscribeMessageReceived((incomingMsg: MessageDto) => {
      const currentPeer = activePeerRef.current;
      const currentConvId = activeConversationIdRef.current;
      const otherPartyId =
        incomingMsg.senderId === user.id
          ? incomingMsg.recipientId
          : incomingMsg.senderId;

      const isForActiveThread = Boolean(
        currentPeer &&
          ((currentConvId && incomingMsg.conversationId === currentConvId) ||
            otherPartyId === currentPeer.id),
      );

      const wasMessageAlreadyKnown = messagesRef.current.some(
        (m) => m.id === incomingMsg.id,
      );

      if (isForActiveThread) {
        if (!currentConvId) {
          setActiveConversationId(incomingMsg.conversationId);
        }

        const viewport = messagesViewportRef.current;
        const isNearBottom = viewport
          ? viewport.scrollHeight - viewport.scrollTop - viewport.clientHeight < 120
          : true;

        if (
          !wasMessageAlreadyKnown &&
          (isNearBottom || incomingMsg.senderId === user.id)
        ) {
          shouldScrollBottomRef.current = true;
        }

        setMessages((prev) => mergeMessagesChronologically(prev, [incomingMsg]));

        if (
          incomingMsg.senderId !== user.id &&
          document.visibilityState === "visible"
        ) {
          void markConversationRead(incomingMsg.conversationId);
        }
      }

      const preview =
        incomingMsg.content.length > 120
          ? `${incomingMsg.content.slice(0, 117)}...`
          : incomingMsg.content;

      const hasExistingConv = conversationsRef.current.some(
        (item) =>
          item.id === incomingMsg.conversationId ||
          item.otherUser.id === otherPartyId,
      );

      if (hasExistingConv) {
        const shouldResetUnread =
          isForActiveThread && document.visibilityState === "visible";
        const isIncoming = incomingMsg.senderId !== user.id;

        setConversations((prev) => {
          const existing = prev.find(
            (item) =>
              item.id === incomingMsg.conversationId ||
              item.otherUser.id === otherPartyId,
          );
          if (!existing) {
            return prev;
          }

          const nextUnread = shouldResetUnread
            ? 0
            : isIncoming && !wasMessageAlreadyKnown
              ? existing.unreadCount + 1
              : existing.unreadCount;

          const updated: ConversationDto = {
            ...existing,
            id: incomingMsg.conversationId,
            lastMessageAt: incomingMsg.createdAt,
            lastMessagePreview: preview,
            unreadCount: nextUnread,
          };

          const others = prev.filter(
            (item) =>
              item.id !== incomingMsg.conversationId &&
              item.otherUser.id !== otherPartyId,
          );
          return [updated, ...others];
        });
      } else if (isForActiveThread && currentPeer) {
        setConversations((prev) => {
          const next = upsertConversationFromMessage(prev, currentPeer, incomingMsg);
          if (incomingMsg.senderId !== user.id && document.visibilityState !== "visible") {
            return next.map((conv) =>
              conv.id === incomingMsg.conversationId
                ? { ...conv, unreadCount: conv.unreadCount + 1 }
                : conv,
            );
          }
          return next;
        });
      } else {
        void messagesApi
          .getConversations(null, 20)
          .then((page) => {
            setConversations((prev) => mergeTopConversations(prev, page.items));
          })
          .catch((err: unknown) => {
            console.debug("Conversation sync after realtime message failed:", err);
          });
      }
    });

    const unsubscribeRead = subscribeMessagesRead(
      (notification: MessagesReadNotificationDto) => {
        if (notification.readerUserId !== user.id) {
          setMessages((prev) =>
            prev.map((msg) =>
              msg.conversationId === notification.conversationId &&
              msg.senderId === user.id &&
              !msg.isRead
                ? { ...msg, isRead: true, readAt: notification.readAt }
                : msg,
            ),
          );
          return;
        }

        setConversations((prev) =>
          prev.map((conv) =>
            conv.id === notification.conversationId
              ? { ...conv, unreadCount: 0 }
              : conv,
          ),
        );
        setMessages((prev) =>
          prev.map((msg) =>
            msg.conversationId === notification.conversationId &&
            msg.recipientId === user.id &&
            !msg.isRead
              ? { ...msg, isRead: true, readAt: notification.readAt }
              : msg,
          ),
        );
        dispatchMessagesUpdatedEvent();
      },
    );

    return () => {
      unsubscribeMsg();
      unsubscribeRead();
    };
  }, [
    isAuthLoading,
    markConversationRead,
    subscribeMessageReceived,
    subscribeMessagesRead,
    user,
  ]);

  // Görünürlük duyarlı uyarlanabilir polling (SignalR bağlı değilken 4.5 sn, bağlıyken 20 sn yedek)
  useEffect(() => {
    if (isAuthLoading || !user) {
      return;
    }

    let cancelled = false;
    const pollIntervalMs =
      connectionStatus === "connected"
        ? DM_POLL_CONNECTED_BACKUP_MS
        : DM_POLL_DISCONNECTED_MS;

    const pollUpdates = async () => {
      if (cancelled || document.visibilityState !== "visible") {
        return;
      }

      const threadToken = activeThreadRequestRef.current;

      try {
        const convPage = await messagesApi.getConversations(null, 20);
        if (cancelled) {
          return;
        }

        setConversations((prev) => mergeTopConversations(prev, convPage.items));

        if (activeThreadRequestRef.current === threadToken && activePeer) {
          const matchedConv = convPage.items.find(
            (c) => c.otherUser.id === activePeer.id,
          );
          if (matchedConv) {
            const nextOther = matchedConv.otherUser;
            if (
              activePeer.userName !== nextOther.userName ||
              activePeer.displayName !== nextOther.displayName ||
              activePeer.avatarUrl !== nextOther.avatarUrl
            ) {
              setActivePeer(nextOther);
            }
            if (!activeConversationId) {
              setActiveConversationId(matchedConv.id);
            }
          }
        }
      } catch (err: unknown) {
        console.debug("Conversation list polling error:", err);
      }

      if (
        cancelled ||
        activeThreadRequestRef.current !== threadToken ||
        !activePeer ||
        isMessagesLoading
      ) {
        return;
      }

      const targetConvId = activeConversationId;
      const targetPeerId = activePeer.id;

      try {
        const latestPage = targetConvId
          ? await messagesApi.getConversationMessages(targetConvId, null, 30)
          : await messagesApi.getWithUser(targetPeerId, null, 30);

        if (cancelled || activeThreadRequestRef.current !== threadToken) {
          return;
        }

        const resolvedConvId =
          targetConvId ?? latestPage.items[0]?.conversationId ?? null;
        if (!targetConvId && resolvedConvId) {
          setActiveConversationId(resolvedConvId);
        }

        const viewport = messagesViewportRef.current;
        const isNearBottom = viewport
          ? viewport.scrollHeight - viewport.scrollTop - viewport.clientHeight < 120
          : true;

        setMessages((prev) => {
          const merged = mergeMessagesChronologically(prev, latestPage.items);
          if (merged.length > prev.length && isNearBottom) {
            shouldScrollBottomRef.current = true;
          }
          return merged;
        });

        const hasUnreadIncoming = latestPage.items.some(
          (msg) => msg.recipientId === user.id && !msg.isRead,
        );
        if (resolvedConvId && hasUnreadIncoming) {
          void markConversationRead(resolvedConvId);
        }
      } catch (err: unknown) {
        console.debug("Active thread polling error:", err);
      }
    };

    const intervalId = setInterval(() => {
      void pollUpdates();
    }, pollIntervalMs);

    const handleVisibilityChange = () => {
      if (!cancelled && document.visibilityState === "visible") {
        void pollUpdates();
      }
    };

    document.addEventListener("visibilitychange", handleVisibilityChange);
    return () => {
      cancelled = true;
      clearInterval(intervalId);
      document.removeEventListener("visibilitychange", handleVisibilityChange);
    };
  }, [
    activeConversationId,
    activePeer,
    connectionStatus,
    isAuthLoading,
    isMessagesLoading,
    markConversationRead,
    user,
  ]);

  const handleLoadMoreConversations = async () => {
    if (!conversationsNextCursor || isLoadingMoreConversations) {
      return;
    }
    setIsLoadingMoreConversations(true);
    try {
      const page = await messagesApi.getConversations(conversationsNextCursor, 20);
      setConversations((prev) => {
        const existingIds = new Set(prev.map((c) => c.id));
        const uniqueNew = page.items.filter((c) => !existingIds.has(c.id));
        return [...prev, ...uniqueNew];
      });
      setConversationsNextCursor(page.nextCursor);
      setConversationsHasMore(page.hasMore);
    } catch (err: unknown) {
      showToast(getErrorMessage(err, "Daha fazla sohbet yüklenemedi."), "danger");
    } finally {
      setIsLoadingMoreConversations(false);
    }
  };

  const handleLoadOlderMessages = async () => {
    if (!activePeer || !olderCursor || isLoadingOlderMessages) {
      return;
    }

    const viewport = messagesViewportRef.current;
    const prevScrollHeight = viewport?.scrollHeight ?? 0;
    const prevScrollTop = viewport?.scrollTop ?? 0;

    setIsLoadingOlderMessages(true);
    try {
      const page = activeConversationId
        ? await messagesApi.getConversationMessages(activeConversationId, olderCursor, 30)
        : await messagesApi.getWithUser(activePeer.id, olderCursor, 30);

      setMessages((prev) => mergeMessagesChronologically(prev, page.items));
      setOlderCursor(page.nextCursor);
      setHasOlderMessages(page.hasMore);

      requestAnimationFrame(() => {
        if (viewport) {
          viewport.scrollTop = viewport.scrollHeight - prevScrollHeight + prevScrollTop;
        }
      });
    } catch (err: unknown) {
      showToast(getErrorMessage(err, "Daha eski mesajlar yüklenemedi."), "danger");
    } finally {
      setIsLoadingOlderMessages(false);
    }
  };

  const submitMessage = async () => {
    if (!user || !activePeer || isSending) {
      return;
    }

    setSendError(null);
    const trimmed = draft.trim();
    if (trimmed.length === 0) {
      setSendError("Boş mesaj gönderilemez.");
      return;
    }
    if (trimmed.length > MAX_MESSAGE_LENGTH) {
      setSendError(`Mesaj en fazla ${MAX_MESSAGE_LENGTH} karakter olabilir.`);
      return;
    }

    setIsSending(true);
    try {
      const sent = await messagesApi.send({
        recipientId: activePeer.id,
        content: trimmed,
      });

      setDraft("");
      setActiveConversationId(sent.conversationId);
      setMessages((prev) => mergeMessagesChronologically(prev, [sent]));
      setConversations((prev) => upsertConversationFromMessage(prev, activePeer, sent));
      shouldScrollBottomRef.current = true;
      dispatchMessagesUpdatedEvent();
    } catch (err: unknown) {
      if (err instanceof ApiError) {
        const contentErr = getFieldError(err.problem.errors, "content");
        setSendError(
          contentErr ?? err.problem.detail ?? err.problem.title ?? err.message,
        );
      } else {
        setSendError(getErrorMessage(err, "Mesaj gönderilemedi."));
      }
    } finally {
      setIsSending(false);
    }
  };

  const handleComposerSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    void submitMessage();
  };

  const handleComposerKeyDown = (event: KeyboardEvent<HTMLTextAreaElement>) => {
    if (event.key === "Enter" && !event.shiftKey) {
      event.preventDefault();
      void submitMessage();
    }
  };

  const handleSelectSearchedUser = (account: UserSummaryDto) => {
    setUserSearchQuery("");
    setDebouncedUserQuery("");
    setSearchedUsers([]);
    void openChatWithPeer({
      id: account.id,
      userName: account.userName,
      displayName: account.displayName,
      avatarUrl: account.avatarUrl,
    });
  };

  const handleBackToList = () => {
    activeThreadRequestRef.current += 1;
    setActivePeer(null);
    setActiveConversationId(null);
    setMessages([]);
    setOlderCursor(null);
    setHasOlderMessages(false);
    setMessagesError(null);
    setSendError(null);
  };

  const handleEnableNotifications = async () => {
    const permission = await requestDesktopNotificationPermission();
    setNotificationPermission(permission);
    if (permission === "granted") {
      showToast("Masaüstü bildirimleri etkinleştirildi.", "success");
    } else if (permission === "denied") {
      showToast("Tarayıcı bildirim izni engellendi.", "warning");
    }
  };

  const nextLoginQuery =
    queryUsername.length > 0
      ? `/messages?username=${encodeURIComponent(queryUsername)}`
      : queryUserId.length > 0
        ? `/messages?userId=${encodeURIComponent(queryUserId)}`
        : "/messages";

  const isChatOpen = activePeer !== null;
  const isCallBusy = Boolean(activeCall || incomingCall);

  return (
    <div className="container-fluid py-0 py-md-3 px-0 px-md-3">
      <div className="row justify-content-center g-0">
        <div className="col-12 col-xl-11">
          {isAuthLoading ? (
            <div className="rl-card p-4 m-3 m-md-0">
              <div className="rl-skeleton rl-skeleton-line-md w-25 mb-3" />
              <div className="rl-skeleton rl-skeleton-user-pill w-100 mb-2" />
              <div className="rl-skeleton rl-skeleton-user-pill w-100 mb-2" />
              <div className="rl-skeleton rl-skeleton-user-pill w-75" />
            </div>
          ) : !user ? (
            <div className="p-3 p-md-0">
              <div className="rl-card p-4 p-md-5 text-center mx-auto rl-auth-card">
                <i
                  className="bi bi-chat-heart-fill fs-1 text-info d-block mb-3"
                  aria-hidden="true"
                />
                <h1 className="h5 fw-bold mb-2">Mesajlar İçin Oturum Aç</h1>
                <p className="text-secondary small mb-4">
                  Diğer içerik üreticileriyle birebir mesajlaşmak için RechLee hesabına
                  giriş yapmalısın.
                </p>
                <div className="d-flex justify-content-center gap-2 flex-wrap">
                  <Link
                    href={`/login?next=${encodeURIComponent(nextLoginQuery)}`}
                    className="btn rl-btn-accent px-4 d-inline-flex align-items-center"
                  >
                    Giriş Yap
                  </Link>
                  <Link
                    href="/register"
                    className="btn btn-outline-light rl-btn-touch px-4 d-inline-flex align-items-center"
                  >
                    Kayıt Ol
                  </Link>
                </div>
              </div>
            </div>
          ) : (
            <section
              aria-label="Direkt mesajlaşma"
              className="rl-dm-shell rl-card overflow-hidden"
            >
              <div className="row g-0 h-100">
                {/* Sol Panel: Sohbet Listesi ve Kullanıcı Arama */}
                <div
                  className={`col-12 col-md-5 col-lg-4 rl-dm-sidebar flex-column h-100 ${
                    isChatOpen ? "d-none d-md-flex" : "d-flex"
                  }`}
                >
                  <header className="p-3 border-bottom border-secondary-subtle">
                    <div className="d-flex align-items-center justify-content-between gap-2 mb-2">
                      <h1 className="h5 fw-bold mb-0">Mesajlar</h1>
                      <div className="d-flex align-items-center gap-1 flex-shrink-0">
                        {notificationPermission === "default" ? (
                          <button
                            type="button"
                            className="btn btn-outline-info btn-sm rl-btn-touch d-inline-flex align-items-center gap-1 px-2"
                            onClick={() => void handleEnableNotifications()}
                            aria-label="Bildirimleri Aç"
                          >
                            <i className="bi bi-bell-fill" aria-hidden="true" />
                            <span className="small fw-semibold">Bildirimleri Aç</span>
                          </button>
                        ) : null}
                        <button
                          type="button"
                          className="rl-icon-btn text-secondary"
                          onClick={() => void loadConversations()}
                          aria-label="Sohbet listesini yenile"
                        >
                          <i className="bi bi-arrow-clockwise" aria-hidden="true" />
                        </button>
                      </div>
                    </div>

                    <div className="input-group">
                      <span className="input-group-text rl-input border-end-0 text-secondary">
                        <i className="bi bi-search" aria-hidden="true" />
                      </span>
                      <input
                        type="search"
                        className="form-control rl-input border-start-0"
                        placeholder="Yeni sohbet için kullanıcı ara..."
                        value={userSearchQuery}
                        onChange={(e) => setUserSearchQuery(e.target.value)}
                        aria-label="Mesaj göndermek için kullanıcı ara"
                      />
                      {userSearchQuery.length > 0 ? (
                        <button
                          type="button"
                          className="btn btn-outline-secondary rl-btn-touch-square"
                          onClick={() => setUserSearchQuery("")}
                          aria-label="Kullanıcı aramasını temizle"
                        >
                          <i className="bi bi-x-lg" aria-hidden="true" />
                        </button>
                      ) : null}
                    </div>
                  </header>

                  <div className="rl-scroll-area flex-grow-1">
                    {debouncedUserQuery.length > 0 ? (
                      <div className="p-2 border-bottom border-secondary-subtle">
                        <div className="px-2 py-1 small fw-semibold text-secondary text-uppercase">
                          Kullanıcılar
                        </div>
                        {isSearchingUsers ? (
                          <div className="p-2 d-flex flex-column gap-2">
                            <div className="rl-skeleton rl-skeleton-user-pill w-100" />
                            <div className="rl-skeleton rl-skeleton-user-pill w-100" />
                          </div>
                        ) : userSearchError ? (
                          <div className="p-2 small text-danger">{userSearchError}</div>
                        ) : searchedUsers.length === 0 ? (
                          <div className="p-2 small text-secondary">
                            Eşleşen kullanıcı bulunamadı.
                          </div>
                        ) : (
                          <div className="d-flex flex-column gap-1">
                            {searchedUsers.map((account) => (
                              <button
                                key={account.id}
                                type="button"
                                className="rl-dm-conv-item w-100 text-start border-0"
                                onClick={() => handleSelectSearchedUser(account)}
                              >
                                <Avatar
                                  src={account.avatarUrl}
                                  displayName={account.displayName}
                                  userName={account.userName}
                                  size="md"
                                />
                                <div className="min-w-0 flex-grow-1">
                                  <div className="fw-semibold small text-truncate">
                                    {account.displayName}
                                  </div>
                                  <div className="text-secondary small text-truncate">
                                    @{account.userName}
                                  </div>
                                </div>
                                <span className="small text-info fw-semibold flex-shrink-0">
                                  Yaz
                                </span>
                              </button>
                            ))}
                          </div>
                        )}
                      </div>
                    ) : null}

                    {isConversationsLoading ? (
                      <div className="p-3 d-flex flex-column gap-2">
                        {[1, 2, 3, 4].map((idx) => (
                          <div
                            key={idx}
                            className="d-flex align-items-center gap-2 p-2"
                          >
                            <div className="rl-skeleton rl-skeleton-avatar" />
                            <div className="flex-grow-1 d-flex flex-column gap-1">
                              <div className="rl-skeleton rl-skeleton-line-md w-50" />
                              <div className="rl-skeleton rl-skeleton-line-sm w-75" />
                            </div>
                          </div>
                        ))}
                      </div>
                    ) : conversationsError ? (
                      <div className="p-4 text-center">
                        <p className="text-danger small mb-3">{conversationsError}</p>
                        <button
                          type="button"
                          className="btn rl-btn-accent btn-sm px-3"
                          onClick={() => void loadConversations()}
                        >
                          Tekrar Dene
                        </button>
                      </div>
                    ) : conversations.length === 0 ? (
                      <div className="p-4 text-center text-secondary">
                        <i
                          className="bi bi-chat-dots fs-1 d-block mb-2"
                          aria-hidden="true"
                        />
                        <p className="fw-semibold text-light mb-1">Henüz sohbet yok</p>
                        <p className="small mb-0">
                          Yukarıdan bir kullanıcı arayıp veya profilinden Mesaj Gönder&apos;e
                          tıklayıp ilk sohbetini başlatabilirsin.
                        </p>
                      </div>
                    ) : (
                      <div className="p-2 d-flex flex-column gap-1">
                        {conversations.map((conv) => {
                          const isSelected =
                            activeConversationId === conv.id ||
                            activePeer?.id === conv.otherUser.id;
                          return (
                            <button
                              key={conv.id}
                              type="button"
                              className={`rl-dm-conv-item w-100 text-start border-0 ${
                                isSelected ? "rl-dm-conv-item-active" : ""
                              }`}
                              onClick={() => void openConversation(conv)}
                            >
                              <Avatar
                                src={conv.otherUser.avatarUrl}
                                displayName={conv.otherUser.displayName}
                                userName={conv.otherUser.userName}
                                size="md"
                              />
                              <div className="min-w-0 flex-grow-1">
                                <div className="d-flex align-items-center justify-content-between gap-2">
                                  <span className="fw-semibold small text-truncate">
                                    {conv.otherUser.displayName}
                                  </span>
                                  {conv.lastMessageAt ? (
                                    <span className="small text-secondary flex-shrink-0">
                                      {formatRelativeTime(conv.lastMessageAt)}
                                    </span>
                                  ) : null}
                                </div>
                                <div className="d-flex align-items-center justify-content-between gap-2">
                                  <span
                                    className={`small text-truncate ${
                                      conv.unreadCount > 0
                                        ? "text-light fw-semibold"
                                        : "text-secondary"
                                    }`}
                                  >
                                    {conv.lastMessagePreview ?? `@${conv.otherUser.userName}`}
                                  </span>
                                  {conv.unreadCount > 0 ? (
                                    <span className="badge rounded-pill rl-unread-badge flex-shrink-0">
                                      {conv.unreadCount > 99 ? "99+" : conv.unreadCount}
                                    </span>
                                  ) : null}
                                </div>
                              </div>
                            </button>
                          );
                        })}

                        {conversationsHasMore ? (
                          <div className="text-center py-2">
                            <button
                              type="button"
                              className="btn btn-outline-light btn-sm rl-btn-touch"
                              onClick={() => void handleLoadMoreConversations()}
                              disabled={isLoadingMoreConversations}
                            >
                              {isLoadingMoreConversations
                                ? "Yükleniyor..."
                                : "Daha Fazla Sohbet"}
                            </button>
                          </div>
                        ) : null}
                      </div>
                    )}
                  </div>
                </div>

                {/* Sağ Panel: Seçili Sohbet Akışı ve Mesaj Formu */}
                <div
                  className={`col-12 col-md-7 col-lg-8 flex-column h-100 ${
                    isChatOpen ? "d-flex" : "d-none d-md-flex"
                  }`}
                >
                  {!activePeer ? (
                    <div className="h-100 d-flex flex-column align-items-center justify-content-center p-4 text-center text-secondary">
                      <i
                        className="bi bi-send-check fs-1 text-info d-block mb-3"
                        aria-hidden="true"
                      />
                      <h2 className="h5 fw-bold text-light mb-2">
                        Sohbet Seç veya Başlat
                      </h2>
                      <p className="small mb-0 rl-dm-empty-hint">
                        Sol taraftan mevcut bir sohbete dokunabilir veya yeni bir
                        kullanıcı arayarak direkt mesaj gönderebilirsin.
                      </p>
                    </div>
                  ) : (
                    <>
                      {/* Sohbet Başlığı */}
                      <header className="px-2 px-sm-3 py-2 border-bottom border-secondary-subtle d-flex align-items-center justify-content-between gap-2">
                        <div className="d-flex align-items-center gap-1 gap-sm-2 min-w-0 flex-grow-1">
                          <button
                            type="button"
                            className="rl-icon-btn d-md-none flex-shrink-0"
                            onClick={handleBackToList}
                            aria-label="Sohbet listesine dön"
                          >
                            <i className="bi bi-arrow-left fs-5" aria-hidden="true" />
                          </button>

                          <Link
                            href={`/profile/${encodeURIComponent(activePeer.userName)}`}
                            className="d-flex align-items-center gap-2 text-decoration-none min-w-0"
                          >
                            <Avatar
                              src={activePeer.avatarUrl}
                              displayName={activePeer.displayName}
                              userName={activePeer.userName}
                              size="sm"
                            />
                            <div className="min-w-0">
                              <div className="fw-semibold small text-truncate">
                                {activePeer.displayName}
                              </div>
                              <div className="text-secondary small text-truncate">
                                @{activePeer.userName}
                              </div>
                            </div>
                          </Link>
                        </div>

                        <div className="d-flex align-items-center gap-1 flex-shrink-0">
                          <button
                            type="button"
                            className="rl-icon-btn text-light"
                            onClick={() => void startCall(activePeer, "audio")}
                            disabled={isCallBusy}
                            aria-label={`@${activePeer.userName} kullanıcısını sesli ara`}
                            title="Sesli Ara"
                          >
                            <i className="bi bi-telephone-fill fs-6" aria-hidden="true" />
                          </button>

                          <button
                            type="button"
                            className="rl-icon-btn text-light"
                            onClick={() => void startCall(activePeer, "video")}
                            disabled={isCallBusy}
                            aria-label={`@${activePeer.userName} kullanıcısını görüntülü ara`}
                            title="Görüntülü Ara"
                          >
                            <i className="bi bi-camera-video-fill fs-6" aria-hidden="true" />
                          </button>

                          <Link
                            href={`/profile/${encodeURIComponent(activePeer.userName)}`}
                            className="btn btn-outline-secondary btn-sm rl-btn-touch flex-shrink-0 d-inline-flex align-items-center px-2 px-sm-3"
                          >
                            Profil
                          </Link>
                        </div>
                      </header>

                      {/* Mesaj Geçmişi Alanı */}
                      <div
                        ref={messagesViewportRef}
                        className="rl-scroll-area flex-grow-1 p-3 d-flex flex-column gap-2"
                      >
                        {isMessagesLoading ? (
                          <div className="d-flex flex-column gap-3 py-2">
                            <div className="rl-skeleton rl-dm-msg-skeleton w-50 align-self-start" />
                            <div className="rl-skeleton rl-dm-msg-skeleton w-50 align-self-end" />
                            <div className="rl-skeleton rl-dm-msg-skeleton w-75 align-self-start" />
                          </div>
                        ) : messagesError ? (
                          <div className="my-auto text-center p-4">
                            <p className="text-danger small mb-3">{messagesError}</p>
                            <button
                              type="button"
                              className="btn rl-btn-accent btn-sm px-3"
                              onClick={() => void openChatWithPeer(activePeer)}
                            >
                              Tekrar Dene
                            </button>
                          </div>
                        ) : (
                          <>
                            {hasOlderMessages ? (
                              <div className="text-center pb-2">
                                <button
                                  type="button"
                                  className="btn btn-outline-light btn-sm rl-btn-touch"
                                  onClick={() => void handleLoadOlderMessages()}
                                  disabled={isLoadingOlderMessages}
                                >
                                  {isLoadingOlderMessages
                                    ? "Yükleniyor..."
                                    : "Daha Eski Mesajlar"}
                                </button>
                              </div>
                            ) : null}

                            {messages.length === 0 ? (
                              <div className="my-auto text-center text-secondary p-4">
                                <i
                                  className="bi bi-chat-square-text fs-1 d-block mb-2"
                                  aria-hidden="true"
                                />
                                <p className="fw-semibold text-light mb-1">
                                  Henüz mesaj bulunmuyor
                                </p>
                                <p className="small mb-0">
                                  @{activePeer.userName} kullanıcısına ilk mesajı
                                  gönder.
                                </p>
                              </div>
                            ) : (
                              messages.map((msg) => {
                                const isOwn = msg.senderId === user.id;
                                return (
                                  <div
                                    key={msg.id}
                                    className={`d-flex flex-column ${
                                      isOwn ? "align-items-end" : "align-items-start"
                                    }`}
                                  >
                                    <div
                                      className={`rl-dm-bubble ${
                                        isOwn ? "rl-dm-bubble-own" : "rl-dm-bubble-peer"
                                      }`}
                                    >
                                      <p className="mb-1 small text-break rl-dm-msg-text">
                                        {msg.content}
                                      </p>
                                      <div className="d-flex align-items-center justify-content-end gap-2 rl-dm-msg-meta">
                                        <span>{formatMessageTime(msg.createdAt)}</span>
                                        {isOwn ? (
                                          <span className="d-inline-flex align-items-center gap-1">
                                            <i
                                              className={`bi ${
                                                msg.isRead
                                                  ? "bi-check2-all text-info"
                                                  : "bi-check2"
                                              }`}
                                              aria-hidden="true"
                                            />
                                            <span>
                                              {msg.isRead ? "Okundu" : "İletildi"}
                                            </span>
                                          </span>
                                        ) : null}
                                      </div>
                                    </div>
                                  </div>
                                );
                              })
                            )}
                            <div ref={messagesEndRef} />
                          </>
                        )}
                      </div>

                      {/* Mesaj Gönderme Formu */}
                      <footer className="p-2 p-md-3 border-top border-secondary-subtle">
                        {sendError ? (
                          <div
                            className="alert alert-danger small py-2 mb-2"
                            role="alert"
                          >
                            {sendError}
                          </div>
                        ) : null}

                        <form onSubmit={handleComposerSubmit} noValidate>
                          <div className="d-flex align-items-end gap-2">
                            <div className="flex-grow-1 min-w-0">
                              <label htmlFor="dmComposerInput" className="visually-hidden">
                                Mesaj metni
                              </label>
                              <textarea
                                id="dmComposerInput"
                                rows={1}
                                maxLength={MAX_MESSAGE_LENGTH}
                                className="form-control rl-input rl-dm-textarea"
                                placeholder={`@${activePeer.userName} kullanıcısına mesaj yaz...`}
                                value={draft}
                                onChange={(e) => {
                                  setDraft(e.target.value);
                                  if (sendError) {
                                    setSendError(null);
                                  }
                                }}
                                onKeyDown={handleComposerKeyDown}
                              />
                            </div>

                            <button
                              type="submit"
                              className="btn rl-btn-accent rl-btn-touch-square px-3 flex-shrink-0"
                              disabled={isSending || draft.trim().length === 0}
                              aria-label="Mesaj gönder"
                            >
                              {isSending ? (
                                <span
                                  className="spinner-border spinner-border-sm"
                                  aria-hidden="true"
                                />
                              ) : (
                                <i className="bi bi-send-fill" aria-hidden="true" />
                              )}
                            </button>
                          </div>
                          <div className="d-flex justify-content-end mt-1">
                            <span className="small text-secondary">
                              {draft.length} / {MAX_MESSAGE_LENGTH}
                            </span>
                          </div>
                        </form>
                      </footer>
                    </>
                  )}
                </div>
              </div>
            </section>
          )}
        </div>
      </div>
    </div>
  );
}

export default function MessagesPage() {
  return (
    <AppShell fullHeightViewport>
      <Suspense
        fallback={
          <div className="container py-4">
            <div className="rl-card p-4">
              <div className="rl-skeleton rl-skeleton-line-md w-25 mb-3" />
              <div className="rl-skeleton rl-skeleton-user-pill w-100 mb-2" />
              <div className="rl-skeleton rl-skeleton-user-pill w-75" />
            </div>
          </div>
        }
      >
        <MessagesContent />
      </Suspense>
    </AppShell>
  );
}
