"use client";

import * as signalR from "@microsoft/signalr";
import { usePathname, useRouter } from "next/navigation";
import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useRef,
  useState,
  type ReactNode,
} from "react";
import {
  CallOverlayModal,
  type ActiveCallSession,
} from "@/components/calls/CallOverlayModal";
import { useAuth } from "@/components/providers/AuthProvider";
import { useToast } from "@/components/providers/ToastProvider";
import { dispatchMessagesUpdatedEvent, getErrorMessage } from "@/lib/api/client";
import {
  playNotificationChime,
  showDesktopNotification,
  startRingtone,
  stopRingtone,
} from "@/lib/utils/notifications";
import type {
  CallAcceptedDto,
  CallCallerDto,
  CallEndedDto,
  CallRejectedDto,
  CallType,
  IncomingCallDto,
  MessageDto,
  MessagesReadNotificationDto,
  StartCallResultDto,
  WebRtcIceCandidateDto,
  WebRtcSdpDto,
} from "@/types/api";

export type SignalRConnectionStatus =
  | "disconnected"
  | "connecting"
  | "connected"
  | "reconnecting";

type MessageReceivedListener = (message: MessageDto) => void;
type MessagesReadListener = (notification: MessagesReadNotificationDto) => void;

interface WsTokenResponse {
  accessToken: string;
  hubUrl: string;
}

interface RealtimeContextValue {
  connectionStatus: SignalRConnectionStatus;
  incomingCall: IncomingCallDto | null;
  activeCall: ActiveCallSession | null;
  startCall: (peer: CallCallerDto, callType: CallType) => Promise<void>;
  acceptIncomingCall: () => Promise<void>;
  rejectIncomingCall: () => Promise<void>;
  endCurrentCall: () => Promise<void>;
  toggleMic: () => void;
  toggleCamera: () => void;
  subscribeMessageReceived: (listener: MessageReceivedListener) => () => void;
  subscribeMessagesRead: (listener: MessagesReadListener) => () => void;
}

const RTC_CONFIGURATION: RTCConfiguration = {
  iceServers: [{ urls: "stun:stun.l.google.com:19302" }],
};

const RECONNECT_RETRY_DELAYS_MS = [0, 2000, 5000, 10000, 30000];
const INITIAL_CONNECT_RETRY_MS = 10000;

const RealtimeContext = createContext<RealtimeContextValue | null>(null);

class WsTokenUnauthorizedError extends Error {
  constructor() {
    super("Oturum süresi doldu. Lütfen yeniden giriş yapınız.");
    this.name = "WsTokenUnauthorizedError";
  }
}

function parseSdpInit(
  rawSdp: string,
  fallbackType: RTCSdpType,
): RTCSessionDescriptionInit {
  try {
    const parsed: unknown = JSON.parse(rawSdp);
    if (
      typeof parsed === "object" &&
      parsed !== null &&
      "sdp" in parsed &&
      typeof (parsed as { sdp: unknown }).sdp === "string"
    ) {
      const obj = parsed as { type?: unknown; sdp: string };
      const sdpType =
        obj.type === "offer" ||
        obj.type === "answer" ||
        obj.type === "pranswer" ||
        obj.type === "rollback"
          ? obj.type
          : fallbackType;
      return { type: sdpType, sdp: obj.sdp };
    }
  } catch (err: unknown) {
    console.debug("SDP payload parsed as raw string:", err);
  }

  return { type: fallbackType, sdp: rawSdp };
}

function parseIceCandidateInit(rawCandidate: string): RTCIceCandidateInit | null {
  const trimmed = rawCandidate.trim();
  if (trimmed.length === 0) {
    return null;
  }

  try {
    const parsed: unknown = JSON.parse(trimmed);
    if (typeof parsed === "object" && parsed !== null) {
      return parsed as RTCIceCandidateInit;
    }
  } catch (err: unknown) {
    console.debug("ICE candidate parsed as raw candidate line:", err);
  }

  return { candidate: trimmed, sdpMid: "0", sdpMLineIndex: 0 };
}

function mapRejectReasonToTurkish(reason: string): string {
  const normalized = reason.trim().toLowerCase();
  switch (normalized) {
    case "busy":
      return "Kullanıcı şu anda başka bir görüşmede.";
    case "declined":
    case "rejected":
      return "Arama karşı tarafça reddedildi.";
    case "missed":
    case "timeout":
      return "Arama yanıtlanmadı.";
    case "offline":
    case "unavailable":
      return "Kullanıcı şu anda çevrimdışı.";
    case "permission_denied":
      return "Karşı taraf mikrofon/kamera izni veremedi.";
    default:
      return reason.trim().length > 0 ? reason : "Arama reddedildi.";
  }
}

function extractSignalRErrorMessage(err: unknown, fallback: string): string {
  const raw = getErrorMessage(err, fallback);
  const hubMarker = "HubException:";
  const markerIndex = raw.indexOf(hubMarker);
  if (markerIndex !== -1) {
    const clean = raw.slice(markerIndex + hubMarker.length).trim();
    if (clean.length > 0) {
      return clean;
    }
  }
  return raw;
}

function formatMediaAccessError(err: unknown, callType: CallType): string {
  if (err instanceof DOMException) {
    const mediaLabel = callType === "video" ? "mikrofon veya kamera" : "mikrofon";
    if (err.name === "NotAllowedError" || err.name === "PermissionDeniedError") {
      return `Arama için ${mediaLabel} izni reddedildi. Tarayıcı ayarlarından izin veriniz.`;
    }
    if (err.name === "NotFoundError" || err.name === "DevicesNotFoundError") {
      return `Cihazınızda kullanılabilir bir ${mediaLabel} bulunamadı.`;
    }
    if (err.name === "NotReadableError" || err.name === "TrackStartError") {
      return `Cihaz ${mediaLabel} donanımı başka bir uygulama tarafından kullanılıyor olabilir.`;
    }
  }

  return getErrorMessage(
    err,
    "Mikrofon veya kamera erişimi sağlanamadı. Lütfen cihaz izinlerini kontrol ediniz.",
  );
}

async function acquireUserMedia(callType: CallType): Promise<MediaStream> {
  if (typeof navigator === "undefined" || !navigator.mediaDevices?.getUserMedia) {
    throw new Error(
      "Tarayıcınız sesli/görüntülü arama için medya erişimini desteklemiyor (HTTPS gerekli olabilir).",
    );
  }

  const preferredConstraints: MediaStreamConstraints = {
    audio: true,
    video:
      callType === "video"
        ? {
            facingMode: "user",
            width: { ideal: 1280 },
            height: { ideal: 720 },
          }
        : false,
  };

  try {
    return await navigator.mediaDevices.getUserMedia(preferredConstraints);
  } catch (err: unknown) {
    if (
      callType === "video" &&
      err instanceof DOMException &&
      err.name === "OverconstrainedError"
    ) {
      return navigator.mediaDevices.getUserMedia({ audio: true, video: true });
    }
    throw new Error(formatMediaAccessError(err, callType));
  }
}

function stopMediaStreamTracks(stream: MediaStream | null): void {
  if (!stream) {
    return;
  }

  for (const track of stream.getTracks()) {
    try {
      track.stop();
    } catch (err: unknown) {
      console.debug("MediaStreamTrack stop warning:", err);
    }
  }
}

async function requestWsTokenPayload(): Promise<WsTokenResponse> {
  const response = await fetch("/api/auth/ws-token", {
    method: "GET",
    credentials: "same-origin",
    cache: "no-store",
    headers: { Accept: "application/json" },
  });

  if (response.status === 401) {
    throw new WsTokenUnauthorizedError();
  }

  if (!response.ok) {
    throw new Error(`Gerçek zamanlı oturum anahtarı alınamadı (${response.status}).`);
  }

  const data = (await response.json()) as Partial<WsTokenResponse>;
  if (
    typeof data.accessToken !== "string" ||
    data.accessToken.length === 0 ||
    typeof data.hubUrl !== "string" ||
    data.hubUrl.length === 0
  ) {
    throw new Error("Geçersiz gerçek zamanlı bağlantı yanıtı alındı.");
  }

  return {
    accessToken: data.accessToken,
    hubUrl: data.hubUrl,
  };
}

export function RealtimeProvider({ children }: { children: ReactNode }) {
  const pathname = usePathname();
  const router = useRouter();
  const { user, isLoading: isAuthLoading, updateCurrentUser } = useAuth();
  const { showToast } = useToast();

  const [connectionStatus, setConnectionStatus] =
    useState<SignalRConnectionStatus>("disconnected");
  const [incomingCall, setIncomingCall] = useState<IncomingCallDto | null>(null);
  const [activeCall, setActiveCall] = useState<ActiveCallSession | null>(null);
  const [localStream, setLocalStream] = useState<MediaStream | null>(null);
  const [remoteStream, setRemoteStream] = useState<MediaStream | null>(null);
  const [remoteStreamRevision, setRemoteStreamRevision] = useState(0);
  const [isAcceptingCall, setIsAcceptingCall] = useState(false);

  const pathnameRef = useRef(pathname);
  const routerRef = useRef(router);
  const userRef = useRef(user);
  const showToastRef = useRef(showToast);
  const updateCurrentUserRef = useRef(updateCurrentUser);

  const hubConnectionRef = useRef<signalR.HubConnection | null>(null);
  const peerConnectionRef = useRef<RTCPeerConnection | null>(null);
  const localStreamRef = useRef<MediaStream | null>(null);
  const remoteStreamRef = useRef<MediaStream | null>(null);
  const pendingIceCandidatesRef = useRef<RTCIceCandidateInit[]>([]);

  const incomingCallRef = useRef<IncomingCallDto | null>(null);
  const activeCallRef = useRef<ActiveCallSession | null>(null);
  const callOperationLockRef = useRef(false);

  const messageListenersRef = useRef<Set<MessageReceivedListener>>(new Set());
  const messagesReadListenersRef = useRef<Set<MessagesReadListener>>(new Set());

  useEffect(() => {
    pathnameRef.current = pathname;
  }, [pathname]);

  useEffect(() => {
    routerRef.current = router;
  }, [router]);

  useEffect(() => {
    userRef.current = user;
  }, [user]);

  useEffect(() => {
    showToastRef.current = showToast;
  }, [showToast]);

  useEffect(() => {
    updateCurrentUserRef.current = updateCurrentUser;
  }, [updateCurrentUser]);

  const cleanupCallResources = useCallback(() => {
    stopRingtone();

    const pc = peerConnectionRef.current;
    if (pc) {
      pc.onicecandidate = null;
      pc.ontrack = null;
      pc.onconnectionstatechange = null;
      pc.oniceconnectionstatechange = null;
      try {
        pc.close();
      } catch (err: unknown) {
        console.debug("PeerConnection close warning:", err);
      }
      peerConnectionRef.current = null;
    }

    stopMediaStreamTracks(localStreamRef.current);
    localStreamRef.current = null;
    setLocalStream(null);

    stopMediaStreamTracks(remoteStreamRef.current);
    remoteStreamRef.current = null;
    setRemoteStream(null);
    setRemoteStreamRevision(0);

    pendingIceCandidatesRef.current = [];

    incomingCallRef.current = null;
    setIncomingCall(null);

    activeCallRef.current = null;
    setActiveCall(null);

    callOperationLockRef.current = false;
    setIsAcceptingCall(false);
  }, []);

  const flushPendingIceCandidates = useCallback(async (pc: RTCPeerConnection) => {
    const queued = pendingIceCandidatesRef.current;
    pendingIceCandidatesRef.current = [];

    for (const candidateInit of queued) {
      try {
        await pc.addIceCandidate(new RTCIceCandidate(candidateInit));
      } catch (err: unknown) {
        console.debug("Queued ICE candidate could not be applied:", err);
      }
    }
  }, []);

  const createPeerConnection = useCallback(
    (
      callId: string,
      connection: signalR.HubConnection,
      outboundStream: MediaStream,
    ): RTCPeerConnection => {
      const pc = new RTCPeerConnection(RTC_CONFIGURATION);

      for (const track of outboundStream.getTracks()) {
        pc.addTrack(track, outboundStream);
      }

      pc.onicecandidate = (event: RTCPeerConnectionIceEvent) => {
        if (!event.candidate) {
          return;
        }
        if (activeCallRef.current?.callId !== callId) {
          return;
        }
        if (connection.state !== signalR.HubConnectionState.Connected) {
          return;
        }

        const serialized = JSON.stringify(event.candidate.toJSON());
        void connection
          .invoke("SendIceCandidate", callId, serialized)
          .catch((err: unknown) => {
            console.debug("SendIceCandidate invocation skipped:", err);
          });
      };

      pc.ontrack = (event: RTCTrackEvent) => {
        if (activeCallRef.current?.callId !== callId) {
          return;
        }

        const inboundStream = remoteStreamRef.current ?? new MediaStream();
        const sourceStream = event.streams[0];
        if (sourceStream) {
          for (const track of sourceStream.getTracks()) {
            if (!inboundStream.getTracks().some((existing) => existing.id === track.id)) {
              inboundStream.addTrack(track);
            }
          }
        } else if (
          event.track &&
          !inboundStream.getTracks().some((existing) => existing.id === event.track.id)
        ) {
          inboundStream.addTrack(event.track);
        }

        remoteStreamRef.current = inboundStream;
        setRemoteStream(inboundStream);
        setRemoteStreamRevision((prev) => prev + 1);
      };

      const markConnectedIfReady = () => {
        const isPeerConnected =
          pc.connectionState === "connected" ||
          pc.iceConnectionState === "connected" ||
          pc.iceConnectionState === "completed";

        if (!isPeerConnected) {
          return;
        }

        setActiveCall((prev) => {
          if (!prev || prev.callId !== callId || prev.status === "connected") {
            return prev;
          }
          const updated: ActiveCallSession = {
            ...prev,
            status: "connected",
            connectedAt: prev.connectedAt ?? Date.now(),
          };
          activeCallRef.current = updated;
          return updated;
        });
      };

      pc.oniceconnectionstatechange = () => {
        markConnectedIfReady();
      };

      pc.onconnectionstatechange = () => {
        markConnectedIfReady();

        if (pc.connectionState === "failed" && activeCallRef.current?.callId === callId) {
          showToastRef.current(
            "Sesli/görüntülü bağlantı kurulamadı. Ağınızı kontrol ediniz.",
            "danger",
          );
          if (connection.state === signalR.HubConnectionState.Connected) {
            void connection.invoke("EndCall", callId).catch((err: unknown) => {
              console.debug("EndCall after connection failure skipped:", err);
            });
          }
          cleanupCallResources();
        }
      };

      peerConnectionRef.current = pc;
      return pc;
    },
    [cleanupCallResources],
  );

  const userId = user?.id ?? null;

  useEffect(() => {
    if (isAuthLoading || !userId) {
      cleanupCallResources();
      setConnectionStatus("disconnected");
      return;
    }

    let isDisposed = false;
    let activeConnection: signalR.HubConnection | null = null;
    let retryTimerId: ReturnType<typeof setTimeout> | null = null;
    let authRejected = false;

    const handleUnauthorizedSession = () => {
      if (authRejected) {
        return;
      }
      authRejected = true;
      cleanupCallResources();
      setConnectionStatus("disconnected");
      updateCurrentUserRef.current(() => null);
    };

    const scheduleReconnectAttempt = () => {
      if (isDisposed || authRejected || retryTimerId !== null) {
        return;
      }

      retryTimerId = setTimeout(() => {
        retryTimerId = null;
        if (!isDisposed && !authRejected && userRef.current?.id === userId) {
          void connectHub();
        }
      }, INITIAL_CONNECT_RETRY_MS);
    };

    const connectHub = async () => {
      if (isDisposed || authRejected) {
        return;
      }

      setConnectionStatus("connecting");

      let initialPayload: WsTokenResponse;
      try {
        initialPayload = await requestWsTokenPayload();
      } catch (err: unknown) {
        if (isDisposed) {
          return;
        }
        if (err instanceof WsTokenUnauthorizedError) {
          handleUnauthorizedSession();
          return;
        }
        console.warn("SignalR initial ws-token fetch failed:", err);
        setConnectionStatus("disconnected");
        scheduleReconnectAttempt();
        return;
      }

      if (isDisposed) {
        return;
      }

      let pendingInitialToken: string | null = initialPayload.accessToken;

      const connection = new signalR.HubConnectionBuilder()
        .withUrl(initialPayload.hubUrl, {
          accessTokenFactory: async () => {
            if (pendingInitialToken) {
              const token = pendingInitialToken;
              pendingInitialToken = null;
              return token;
            }

            try {
              const refreshed = await requestWsTokenPayload();
              return refreshed.accessToken;
            } catch (err: unknown) {
              if (err instanceof WsTokenUnauthorizedError) {
                handleUnauthorizedSession();
              }
              throw err;
            }
          },
          withCredentials: false,
        })
        .withAutomaticReconnect(RECONNECT_RETRY_DELAYS_MS)
        .configureLogging(signalR.LogLevel.Warning)
        .build();

      activeConnection = connection;
      hubConnectionRef.current = connection;

      const onReceiveMessage = (message: MessageDto) => {
        dispatchMessagesUpdatedEvent();
        for (const listener of messageListenersRef.current) {
          listener(message);
        }

        const currentUserId = userRef.current?.id;
        if (!currentUserId || message.senderId === currentUserId) {
          return;
        }

        const isTabHidden = document.visibilityState !== "visible";
        const isMessagesVisible =
          pathnameRef.current.startsWith("/messages") && !isTabHidden;

        if (!isMessagesVisible) {
          const toastPreview =
            message.content.length > 72
              ? `${message.content.slice(0, 69)}...`
              : message.content;
          showToastRef.current(`Yeni mesaj: ${toastPreview}`, "info");
        }

        if (!isMessagesVisible || isTabHidden) {
          playNotificationChime();
        }

        if (isTabHidden) {
          const notificationBody =
            message.content.length > 100
              ? `${message.content.slice(0, 97)}...`
              : message.content;
          showDesktopNotification({
            title: "RechLee — Yeni Mesaj",
            body: notificationBody,
            tag: `rechlee-msg-${message.conversationId}`,
            onClick: () => {
              routerRef.current.push(
                `/messages?userId=${encodeURIComponent(message.senderId)}`,
              );
            },
          });
        }
      };

      const onMessagesRead = (notification: MessagesReadNotificationDto) => {
        for (const listener of messagesReadListenersRef.current) {
          listener(notification);
        }
      };

      const onIncomingCall = (call: IncomingCallDto) => {
        if (incomingCallRef.current?.callId === call.callId) {
          return;
        }

        if (activeCallRef.current !== null || incomingCallRef.current !== null) {
          if (connection.state === signalR.HubConnectionState.Connected) {
            void connection
              .invoke("RejectCall", call.callId)
              .catch((err: unknown) => {
                console.debug("Auto busy call rejection skipped:", err);
              });
          }
          return;
        }

        incomingCallRef.current = call;
        setIncomingCall(call);
        startRingtone();

        const callLabel =
          call.callType === "video" ? "Görüntülü arama" : "Sesli arama";
        showToastRef.current(
          `${call.caller.displayName} (@${call.caller.userName}) — ${callLabel}`,
          "info",
        );

        if (document.visibilityState !== "visible") {
          showDesktopNotification({
            title: `${callLabel} — ${call.caller.displayName}`,
            body: `@${call.caller.userName} sizi arıyor.`,
            tag: `rechlee-call-${call.callId}`,
            onClick: () => {
              routerRef.current.push("/messages");
            },
          });
        }
      };

      const onCallAccepted = async (data: CallAcceptedDto) => {
        const current = activeCallRef.current;
        const pc = peerConnectionRef.current;
        if (!current || current.callId !== data.callId || !pc) {
          return;
        }

        setActiveCall((prev) => {
          if (!prev || prev.callId !== data.callId) {
            return prev;
          }
          const next: ActiveCallSession = {
            ...prev,
            status: prev.status === "connected" ? "connected" : "connecting",
          };
          activeCallRef.current = next;
          return next;
        });

        try {
          const offer = await pc.createOffer();
          await pc.setLocalDescription(offer);
          await connection.invoke("SendOffer", data.callId, JSON.stringify(offer));
        } catch (err: unknown) {
          console.error("WebRTC offer creation/send failed:", err);
          showToastRef.current("Arama bağlantısı başlatılamadı.", "danger");
          if (connection.state === signalR.HubConnectionState.Connected) {
            void connection.invoke("EndCall", data.callId).catch((endErr: unknown) => {
              console.debug("EndCall after offer failure skipped:", endErr);
            });
          }
          cleanupCallResources();
        }
      };

      const onCallRejected = (data: CallRejectedDto) => {
        const matchesActive = activeCallRef.current?.callId === data.callId;
        const matchesIncoming = incomingCallRef.current?.callId === data.callId;
        if (!matchesActive && !matchesIncoming) {
          return;
        }

        cleanupCallResources();
        showToastRef.current(mapRejectReasonToTurkish(data.reason), "info");
      };

      const onCallEnded = (data: CallEndedDto) => {
        const matchesActive = activeCallRef.current?.callId === data.callId;
        const matchesIncoming = incomingCallRef.current?.callId === data.callId;
        if (!matchesActive && !matchesIncoming) {
          return;
        }

        const wasIncomingRinging = matchesIncoming && !matchesActive;
        cleanupCallResources();
        showToastRef.current(
          wasIncomingRinging
            ? "Arayan çağrıyı sonlandırdı."
            : "Görüşme sonlandırıldı.",
          "info",
        );
      };

      const onReceiveOffer = async (data: WebRtcSdpDto) => {
        const current = activeCallRef.current;
        const pc = peerConnectionRef.current;
        if (!current || current.callId !== data.callId || !pc) {
          return;
        }

        try {
          const offerInit = parseSdpInit(data.sdp, "offer");
          await pc.setRemoteDescription(new RTCSessionDescription(offerInit));
          await flushPendingIceCandidates(pc);
          const answer = await pc.createAnswer();
          await pc.setLocalDescription(answer);
          await connection.invoke("SendAnswer", data.callId, JSON.stringify(answer));
        } catch (err: unknown) {
          console.error("WebRTC offer handling failed:", err);
          showToastRef.current("Gelen arama bağlantısı kurulamadı.", "danger");
          if (connection.state === signalR.HubConnectionState.Connected) {
            void connection.invoke("EndCall", data.callId).catch((endErr: unknown) => {
              console.debug("EndCall after answer failure skipped:", endErr);
            });
          }
          cleanupCallResources();
        }
      };

      const onReceiveAnswer = async (data: WebRtcSdpDto) => {
        const current = activeCallRef.current;
        const pc = peerConnectionRef.current;
        if (!current || current.callId !== data.callId || !pc) {
          return;
        }

        try {
          const answerInit = parseSdpInit(data.sdp, "answer");
          await pc.setRemoteDescription(new RTCSessionDescription(answerInit));
          await flushPendingIceCandidates(pc);
        } catch (err: unknown) {
          console.error("WebRTC answer handling failed:", err);
          showToastRef.current("Arama yanıtı işlenemedi.", "danger");
          if (connection.state === signalR.HubConnectionState.Connected) {
            void connection.invoke("EndCall", data.callId).catch((endErr: unknown) => {
              console.debug("EndCall after remote answer failure skipped:", endErr);
            });
          }
          cleanupCallResources();
        }
      };

      const onReceiveIceCandidate = async (data: WebRtcIceCandidateDto) => {
        const current = activeCallRef.current;
        if (!current || current.callId !== data.callId) {
          return;
        }

        const candidateInit = parseIceCandidateInit(data.candidate);
        if (!candidateInit) {
          return;
        }

        const pc = peerConnectionRef.current;
        if (!pc || !pc.remoteDescription) {
          pendingIceCandidatesRef.current.push(candidateInit);
          return;
        }

        try {
          await pc.addIceCandidate(new RTCIceCandidate(candidateInit));
        } catch (err: unknown) {
          console.debug("Failed to apply remote ICE candidate:", err);
        }
      };

      connection.on("ReceiveMessage", onReceiveMessage);
      connection.on("MessagesRead", onMessagesRead);
      connection.on("IncomingCall", onIncomingCall);
      connection.on("CallAccepted", (payload: CallAcceptedDto) => {
        void onCallAccepted(payload);
      });
      connection.on("CallRejected", onCallRejected);
      connection.on("CallEnded", onCallEnded);
      connection.on("ReceiveOffer", (payload: WebRtcSdpDto) => {
        void onReceiveOffer(payload);
      });
      connection.on("ReceiveAnswer", (payload: WebRtcSdpDto) => {
        void onReceiveAnswer(payload);
      });
      connection.on("ReceiveIceCandidate", (payload: WebRtcIceCandidateDto) => {
        void onReceiveIceCandidate(payload);
      });

      connection.onreconnecting(() => {
        if (!isDisposed) {
          setConnectionStatus("reconnecting");
        }
      });

      connection.onreconnected(() => {
        if (!isDisposed) {
          setConnectionStatus("connected");
        }
      });

      connection.onclose((err?: Error) => {
        if (isDisposed) {
          return;
        }

        if (err) {
          console.warn("SignalR connection closed with error:", err);
        }

        setConnectionStatus("disconnected");
        if (activeCallRef.current || incomingCallRef.current) {
          cleanupCallResources();
          showToastRef.current(
            "Bağlantı kesildiği için aktif çağrı sonlandırıldı.",
            "warning",
          );
        }

        scheduleReconnectAttempt();
      });

      try {
        await connection.start();
        if (isDisposed) {
          await connection.stop();
          return;
        }
        setConnectionStatus("connected");
      } catch (err: unknown) {
        if (isDisposed) {
          return;
        }

        if (err instanceof WsTokenUnauthorizedError) {
          handleUnauthorizedSession();
          return;
        }

        console.warn("SignalR connection start failed:", err);
        setConnectionStatus("disconnected");
        scheduleReconnectAttempt();
      }
    };

    void connectHub();

    return () => {
      isDisposed = true;

      if (retryTimerId !== null) {
        clearTimeout(retryTimerId);
        retryTimerId = null;
      }

      const conn = activeConnection ?? hubConnectionRef.current;
      const pendingActiveCallId = activeCallRef.current?.callId;
      const pendingIncomingCallId = incomingCallRef.current?.callId;

      if (conn && conn.state === signalR.HubConnectionState.Connected) {
        if (pendingActiveCallId) {
          void conn.invoke("EndCall", pendingActiveCallId).catch((err: unknown) => {
            console.debug("Cleanup EndCall skipped:", err);
          });
        } else if (pendingIncomingCallId) {
          void conn
            .invoke("RejectCall", pendingIncomingCallId)
            .catch((err: unknown) => {
              console.debug("Cleanup RejectCall skipped:", err);
            });
        }
      }

      cleanupCallResources();

      if (conn) {
        conn.off("ReceiveMessage");
        conn.off("MessagesRead");
        conn.off("IncomingCall");
        conn.off("CallAccepted");
        conn.off("CallRejected");
        conn.off("CallEnded");
        conn.off("ReceiveOffer");
        conn.off("ReceiveAnswer");
        conn.off("ReceiveIceCandidate");
        void conn.stop().catch((err: unknown) => {
          console.debug("SignalR connection stop warning:", err);
        });
      }

      if (hubConnectionRef.current === conn) {
        hubConnectionRef.current = null;
      }
      setConnectionStatus("disconnected");
    };
  }, [cleanupCallResources, createPeerConnection, flushPendingIceCandidates, isAuthLoading, userId]);

  const startCall = useCallback(
    async (peer: CallCallerDto, callType: CallType): Promise<void> => {
      if (!userRef.current) {
        showToastRef.current("Arama başlatmak için giriş yapmalısınız.", "warning");
        return;
      }

      if (peer.id === userRef.current.id) {
        showToastRef.current("Kendinizi arayamazsınız.", "warning");
        return;
      }

      if (
        activeCallRef.current ||
        incomingCallRef.current ||
        callOperationLockRef.current
      ) {
        showToastRef.current("Zaten devam eden bir aramanız bulunuyor.", "warning");
        return;
      }

      const connection = hubConnectionRef.current;
      if (!connection || connection.state !== signalR.HubConnectionState.Connected) {
        showToastRef.current(
          "Arama bağlantısı henüz hazır değil. Lütfen birkaç saniye sonra tekrar deneyiniz.",
          "warning",
        );
        return;
      }

      callOperationLockRef.current = true;
      let acquiredStream: MediaStream | null = null;

      try {
        acquiredStream = await acquireUserMedia(callType);
        if (
          !userRef.current ||
          connection.state !== signalR.HubConnectionState.Connected
        ) {
          stopMediaStreamTracks(acquiredStream);
          showToastRef.current("Arama sunucusuyla bağlantı kurulamadı.", "danger");
          return;
        }

        const result = await connection.invoke<StartCallResultDto>(
          "StartCall",
          peer.id,
          callType,
        );

        localStreamRef.current = acquiredStream;
        setLocalStream(acquiredStream);

        createPeerConnection(result.callId, connection, acquiredStream);

        const session: ActiveCallSession = {
          callId: result.callId,
          peer,
          callType,
          direction: "outgoing",
          status: "outgoing",
          connectedAt: null,
          isMicMuted: false,
          isCameraOff: false,
        };
        activeCallRef.current = session;
        setActiveCall(session);
      } catch (err: unknown) {
        stopMediaStreamTracks(acquiredStream);
        cleanupCallResources();
        showToastRef.current(
          extractSignalRErrorMessage(err, "Arama başlatılamadı."),
          "danger",
        );
      } finally {
        callOperationLockRef.current = false;
      }
    },
    [cleanupCallResources, createPeerConnection],
  );

  const acceptIncomingCall = useCallback(async (): Promise<void> => {
    const incoming = incomingCallRef.current;
    if (!incoming || callOperationLockRef.current) {
      return;
    }

    const connection = hubConnectionRef.current;
    if (!connection || connection.state !== signalR.HubConnectionState.Connected) {
      cleanupCallResources();
      showToastRef.current("Bağlantı koptuğu için arama cevaplanamadı.", "danger");
      return;
    }

    callOperationLockRef.current = true;
    setIsAcceptingCall(true);
    stopRingtone();

    let acquiredStream: MediaStream | null = null;
    try {
      acquiredStream = await acquireUserMedia(incoming.callType);

      if (
        !incomingCallRef.current ||
        incomingCallRef.current.callId !== incoming.callId
      ) {
        stopMediaStreamTracks(acquiredStream);
        showToastRef.current("Arayan çağrıyı sonlandırdı.", "info");
        return;
      }

      if (connection.state !== signalR.HubConnectionState.Connected) {
        stopMediaStreamTracks(acquiredStream);
        cleanupCallResources();
        showToastRef.current("Arama bağlantısı kesildi.", "danger");
        return;
      }

      localStreamRef.current = acquiredStream;
      setLocalStream(acquiredStream);

      createPeerConnection(incoming.callId, connection, acquiredStream);

      incomingCallRef.current = null;
      setIncomingCall(null);

      const session: ActiveCallSession = {
        callId: incoming.callId,
        peer: incoming.caller,
        callType: incoming.callType,
        direction: "incoming",
        status: "connecting",
        connectedAt: null,
        isMicMuted: false,
        isCameraOff: false,
      };
      activeCallRef.current = session;
      setActiveCall(session);

      await connection.invoke("AcceptCall", incoming.callId);
    } catch (err: unknown) {
      stopMediaStreamTracks(acquiredStream);
      if (
        incomingCallRef.current?.callId === incoming.callId &&
        connection.state === signalR.HubConnectionState.Connected
      ) {
        void connection
          .invoke("RejectCall", incoming.callId)
          .catch((rejectErr: unknown) => {
            console.debug("RejectCall after media failure skipped:", rejectErr);
          });
      }
      cleanupCallResources();
      showToastRef.current(
        extractSignalRErrorMessage(err, "Arama cevaplanamadı."),
        "danger",
      );
    } finally {
      callOperationLockRef.current = false;
      setIsAcceptingCall(false);
    }
  }, [cleanupCallResources, createPeerConnection]);

  const rejectIncomingCall = useCallback(async (): Promise<void> => {
    const incoming = incomingCallRef.current;
    if (!incoming) {
      return;
    }

    const connection = hubConnectionRef.current;
    stopRingtone();
    incomingCallRef.current = null;
    setIncomingCall(null);

    if (connection && connection.state === signalR.HubConnectionState.Connected) {
      try {
        await connection.invoke("RejectCall", incoming.callId);
      } catch (err: unknown) {
        console.debug("RejectCall invocation warning:", err);
      }
    }
  }, []);

  const endCurrentCall = useCallback(async (): Promise<void> => {
    const current = activeCallRef.current;
    if (!current) {
      return;
    }

    const connection = hubConnectionRef.current;
    cleanupCallResources();

    if (connection && connection.state === signalR.HubConnectionState.Connected) {
      try {
        await connection.invoke("EndCall", current.callId);
      } catch (err: unknown) {
        console.debug("EndCall invocation warning:", err);
      }
    }
  }, [cleanupCallResources]);

  const toggleMic = useCallback(() => {
    const current = activeCallRef.current;
    if (!current) {
      return;
    }

    const nextMuted = !current.isMicMuted;
    const stream = localStreamRef.current;
    if (stream) {
      for (const track of stream.getAudioTracks()) {
        track.enabled = !nextMuted;
      }
    }

    const updated: ActiveCallSession = {
      ...current,
      isMicMuted: nextMuted,
    };
    activeCallRef.current = updated;
    setActiveCall(updated);
  }, []);

  const toggleCamera = useCallback(() => {
    const current = activeCallRef.current;
    if (!current || current.callType !== "video") {
      return;
    }

    const nextCameraOff = !current.isCameraOff;
    const stream = localStreamRef.current;
    if (stream) {
      for (const track of stream.getVideoTracks()) {
        track.enabled = !nextCameraOff;
      }
    }

    const updated: ActiveCallSession = {
      ...current,
      isCameraOff: nextCameraOff,
    };
    activeCallRef.current = updated;
    setActiveCall(updated);
  }, []);

  const subscribeMessageReceived = useCallback(
    (listener: MessageReceivedListener): (() => void) => {
      messageListenersRef.current.add(listener);
      return () => {
        messageListenersRef.current.delete(listener);
      };
    },
    [],
  );

  const subscribeMessagesRead = useCallback(
    (listener: MessagesReadListener): (() => void) => {
      messagesReadListenersRef.current.add(listener);
      return () => {
        messagesReadListenersRef.current.delete(listener);
      };
    },
    [],
  );

  return (
    <RealtimeContext.Provider
      value={{
        connectionStatus,
        incomingCall,
        activeCall,
        startCall,
        acceptIncomingCall,
        rejectIncomingCall,
        endCurrentCall,
        toggleMic,
        toggleCamera,
        subscribeMessageReceived,
        subscribeMessagesRead,
      }}
    >
      {children}
      <CallOverlayModal
        incomingCall={incomingCall}
        activeCall={activeCall}
        localStream={localStream}
        remoteStream={remoteStream}
        remoteStreamRevision={remoteStreamRevision}
        isAcceptingCall={isAcceptingCall}
        onAcceptIncomingCall={() => void acceptIncomingCall()}
        onRejectIncomingCall={() => void rejectIncomingCall()}
        onEndCurrentCall={() => void endCurrentCall()}
        onToggleMic={toggleMic}
        onToggleCamera={toggleCamera}
      />
    </RealtimeContext.Provider>
  );
}

export function useRealtime(): RealtimeContextValue {
  const ctx = useContext(RealtimeContext);
  if (!ctx) {
    throw new Error("useRealtime must be used within RealtimeProvider");
  }
  return ctx;
}
