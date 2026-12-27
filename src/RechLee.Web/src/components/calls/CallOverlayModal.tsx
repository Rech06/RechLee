"use client";

import { useEffect, useRef, useState } from "react";
import { Avatar } from "@/components/ui/Avatar";
import type { CallCallerDto, CallType, IncomingCallDto } from "@/types/api";

export type ActiveCallStatus = "outgoing" | "connecting" | "connected";

export interface ActiveCallSession {
  callId: string;
  peer: CallCallerDto;
  callType: CallType;
  direction: "outgoing" | "incoming";
  status: ActiveCallStatus;
  connectedAt: number | null;
  isMicMuted: boolean;
  isCameraOff: boolean;
}

interface CallOverlayModalProps {
  incomingCall: IncomingCallDto | null;
  activeCall: ActiveCallSession | null;
  localStream: MediaStream | null;
  remoteStream: MediaStream | null;
  remoteStreamRevision: number;
  isAcceptingCall: boolean;
  onAcceptIncomingCall: () => void;
  onRejectIncomingCall: () => void;
  onEndCurrentCall: () => void;
  onToggleMic: () => void;
  onToggleCamera: () => void;
}

function formatCallDuration(totalSeconds: number): string {
  const safeSeconds = Math.max(0, Math.floor(totalSeconds));
  const hours = Math.floor(safeSeconds / 3600);
  const minutes = Math.floor((safeSeconds % 3600) / 60);
  const seconds = safeSeconds % 60;

  const mm = String(minutes).padStart(2, "0");
  const ss = String(seconds).padStart(2, "0");

  if (hours > 0) {
    return `${String(hours).padStart(2, "0")}:${mm}:${ss}`;
  }
  return `${mm}:${ss}`;
}

function getCallStatusLabel(status: ActiveCallStatus): string {
  switch (status) {
    case "outgoing":
      return "Aranıyor...";
    case "connecting":
      return "Bağlanıyor...";
    case "connected":
      return "Görüşmede";
  }
}

export function CallOverlayModal({
  incomingCall,
  activeCall,
  localStream,
  remoteStream,
  remoteStreamRevision,
  isAcceptingCall,
  onAcceptIncomingCall,
  onRejectIncomingCall,
  onEndCurrentCall,
  onToggleMic,
  onToggleCamera,
}: CallOverlayModalProps) {
  const remoteAudioRef = useRef<HTMLAudioElement | null>(null);
  const remoteVideoRef = useRef<HTMLVideoElement | null>(null);
  const localVideoRef = useRef<HTMLVideoElement | null>(null);

  const [elapsedSeconds, setElapsedSeconds] = useState(0);

  useEffect(() => {
    if (!activeCall || activeCall.status !== "connected" || !activeCall.connectedAt) {
      setElapsedSeconds(0);
      return;
    }

    const connectedTimestamp = activeCall.connectedAt;
    const syncElapsed = () => {
      setElapsedSeconds(Math.max(0, Math.floor((Date.now() - connectedTimestamp) / 1000)));
    };

    syncElapsed();
    const timerId = setInterval(syncElapsed, 1000);
    return () => clearInterval(timerId);
  }, [activeCall]);

  useEffect(() => {
    if (!activeCall || activeCall.callType !== "audio") {
      return;
    }

    const audioEl = remoteAudioRef.current;
    if (!audioEl) {
      return;
    }

    if (audioEl.srcObject !== remoteStream) {
      audioEl.srcObject = remoteStream;
    }

    if (remoteStream) {
      void audioEl.play().catch((err: unknown) => {
        console.debug("Remote audio playback waiting for interaction:", err);
      });
    }
  }, [activeCall, remoteStream, remoteStreamRevision]);

  useEffect(() => {
    if (!activeCall || activeCall.callType !== "video") {
      return;
    }

    const videoEl = remoteVideoRef.current;
    if (!videoEl) {
      return;
    }

    if (videoEl.srcObject !== remoteStream) {
      videoEl.srcObject = remoteStream;
    }

    if (remoteStream) {
      void videoEl.play().catch((err: unknown) => {
        console.debug("Remote video playback waiting for interaction:", err);
      });
    }
  }, [activeCall, remoteStream, remoteStreamRevision]);

  useEffect(() => {
    if (!activeCall || activeCall.callType !== "video") {
      return;
    }

    const localEl = localVideoRef.current;
    if (!localEl) {
      return;
    }

    if (localEl.srcObject !== localStream) {
      localEl.srcObject = localStream;
    }

    if (localStream) {
      void localEl.play().catch((err: unknown) => {
        console.debug("Local video preview playback warning:", err);
      });
    }
  }, [activeCall, localStream]);

  if (!incomingCall && !activeCall) {
    return null;
  }

  if (incomingCall && !activeCall) {
    const isVideoIncoming = incomingCall.callType === "video";
    return (
      <>
        <div className="rl-call-backdrop" aria-hidden="true" />
        <div
          className="rl-call-dialog-wrap"
          role="dialog"
          aria-modal="true"
          aria-labelledby="rlIncomingCallTitle"
        >
          <div className="rl-call-card p-4 text-center">
            <div className="mb-3">
              <span className="rl-call-type-pill">
                <i
                  className={`bi ${
                    isVideoIncoming ? "bi-camera-video-fill" : "bi-telephone-fill"
                  }`}
                  aria-hidden="true"
                />
                <span>{isVideoIncoming ? "Gelen Görüntülü Arama" : "Gelen Sesli Arama"}</span>
              </span>
            </div>

            <div className="my-3 d-flex justify-content-center">
              <div className="rl-call-pulse-wrap">
                <span className="rl-call-pulse-ring" aria-hidden="true" />
                <span
                  className="rl-call-pulse-ring rl-call-pulse-ring-secondary"
                  aria-hidden="true"
                />
                <Avatar
                  src={incomingCall.caller.avatarUrl}
                  displayName={incomingCall.caller.displayName}
                  userName={incomingCall.caller.userName}
                  size="lg"
                />
              </div>
            </div>

            <h2 id="rlIncomingCallTitle" className="h5 fw-bold mb-1 text-truncate">
              {incomingCall.caller.displayName}
            </h2>
            <p className="text-secondary small mb-4 text-truncate">
              @{incomingCall.caller.userName}
            </p>

            <div className="d-flex align-items-center justify-content-center gap-3 flex-wrap">
              <button
                type="button"
                className="rl-call-ctrl-btn rl-call-ctrl-btn-end px-4"
                onClick={onRejectIncomingCall}
                disabled={isAcceptingCall}
                aria-label="Gelen aramayı reddet"
              >
                <i className="bi bi-telephone-x-fill" aria-hidden="true" />
                <span>Reddet</span>
              </button>

              <button
                type="button"
                className="rl-call-ctrl-btn rl-call-ctrl-btn-accept px-4"
                onClick={onAcceptIncomingCall}
                disabled={isAcceptingCall}
                aria-label="Gelen aramayı cevapla"
              >
                {isAcceptingCall ? (
                  <span
                    className="spinner-border spinner-border-sm"
                    aria-hidden="true"
                  />
                ) : (
                  <i
                    className={`bi ${
                      isVideoIncoming ? "bi-camera-video-fill" : "bi-telephone-fill"
                    }`}
                    aria-hidden="true"
                  />
                )}
                <span>{isAcceptingCall ? "Bağlanıyor..." : "Cevapla"}</span>
              </button>
            </div>
          </div>
        </div>
      </>
    );
  }

  if (!activeCall) {
    return null;
  }

  const isVideoCall = activeCall.callType === "video";
  const hasRemoteVideo = Boolean(
    remoteStream && remoteStream.getVideoTracks().length > 0,
  );
  const statusLabel = getCallStatusLabel(activeCall.status);

  return (
    <>
      <div className="rl-call-backdrop" aria-hidden="true" />
      <div
        className="rl-call-dialog-wrap"
        role="dialog"
        aria-modal="true"
        aria-labelledby="rlActiveCallTitle"
      >
        <div
          className={`rl-call-card ${isVideoCall ? "rl-call-card-video" : ""}`}
        >
          {isVideoCall ? (
            <div className="rl-call-video-stage">
              <video
                ref={remoteVideoRef}
                autoPlay
                playsInline
                className="rl-call-remote-video"
              />

              {!hasRemoteVideo || activeCall.status !== "connected" ? (
                <div className="rl-call-stage-placeholder">
                  <div className="rl-call-pulse-wrap mb-3">
                    {activeCall.status !== "connected" ? (
                      <>
                        <span className="rl-call-pulse-ring" aria-hidden="true" />
                        <span
                          className="rl-call-pulse-ring rl-call-pulse-ring-secondary"
                          aria-hidden="true"
                        />
                      </>
                    ) : null}
                    <Avatar
                      src={activeCall.peer.avatarUrl}
                      displayName={activeCall.peer.displayName}
                      userName={activeCall.peer.userName}
                      size="lg"
                    />
                  </div>
                  <div className="fw-bold fs-5 mb-1">{activeCall.peer.displayName}</div>
                  <div className="text-secondary small mb-2">
                    @{activeCall.peer.userName}
                  </div>
                  <span className="rl-call-type-pill">{statusLabel}</span>
                </div>
              ) : null}

              <div className="rl-call-stage-topbar d-flex align-items-start justify-content-between gap-2">
                <div className="min-w-0">
                  <h2
                    id="rlActiveCallTitle"
                    className="h6 fw-bold mb-0 text-truncate text-white"
                  >
                    {activeCall.peer.displayName}
                  </h2>
                  <div className="small text-light opacity-75 text-truncate">
                    @{activeCall.peer.userName} · {statusLabel}
                  </div>
                </div>

                {activeCall.status === "connected" ? (
                  <span className="rl-call-timer-pill flex-shrink-0">
                    <span className="rl-call-status-dot" aria-hidden="true" />
                    <span>{formatCallDuration(elapsedSeconds)}</span>
                  </span>
                ) : null}
              </div>

              <div className="rl-call-local-pip">
                <video
                  ref={localVideoRef}
                  autoPlay
                  playsInline
                  muted
                  className="rl-call-local-video rl-camera-mirror"
                />
                {activeCall.isCameraOff ? (
                  <div className="rl-call-pip-off">
                    <i className="bi bi-camera-video-off fs-5 mb-1" aria-hidden="true" />
                    <span className="small">Kapalı</span>
                  </div>
                ) : null}
              </div>
            </div>
          ) : (
            <div className="p-4 text-center">
              <audio ref={remoteAudioRef} autoPlay playsInline />

              <div className="mb-3">
                <span className="rl-call-type-pill">
                  <i className="bi bi-telephone-fill" aria-hidden="true" />
                  <span>Sesli Görüşme</span>
                </span>
              </div>

              <div className="my-3 d-flex justify-content-center">
                <div className="rl-call-pulse-wrap">
                  {activeCall.status !== "connected" ? (
                    <>
                      <span className="rl-call-pulse-ring" aria-hidden="true" />
                      <span
                        className="rl-call-pulse-ring rl-call-pulse-ring-secondary"
                        aria-hidden="true"
                      />
                    </>
                  ) : null}
                  <Avatar
                    src={activeCall.peer.avatarUrl}
                    displayName={activeCall.peer.displayName}
                    userName={activeCall.peer.userName}
                    size="lg"
                  />
                </div>
              </div>

              <h2 id="rlActiveCallTitle" className="h5 fw-bold mb-1 text-truncate">
                {activeCall.peer.displayName}
              </h2>
              <p className="text-secondary small mb-3 text-truncate">
                @{activeCall.peer.userName}
              </p>

              <div className="d-flex align-items-center justify-content-center gap-2 mb-2">
                <span className="small text-secondary">{statusLabel}</span>
                {activeCall.status === "connected" ? (
                  <span className="rl-call-timer-pill">
                    <span className="rl-call-status-dot" aria-hidden="true" />
                    <span>{formatCallDuration(elapsedSeconds)}</span>
                  </span>
                ) : null}
              </div>
            </div>
          )}

          <div className="rl-call-controls">
            <button
              type="button"
              className={`rl-call-ctrl-btn ${
                activeCall.isMicMuted ? "rl-call-ctrl-btn-muted" : ""
              }`}
              onClick={onToggleMic}
              aria-label={activeCall.isMicMuted ? "Mikrofonu aç" : "Mikrofonu kapat"}
              aria-pressed={activeCall.isMicMuted}
            >
              <i
                className={`bi ${
                  activeCall.isMicMuted ? "bi-mic-mute-fill" : "bi-mic-fill"
                } fs-5`}
                aria-hidden="true"
              />
              <span className="d-none d-sm-inline">
                {activeCall.isMicMuted ? "Sesi Aç" : "Sessize Al"}
              </span>
            </button>

            {isVideoCall ? (
              <button
                type="button"
                className={`rl-call-ctrl-btn ${
                  activeCall.isCameraOff ? "rl-call-ctrl-btn-muted" : ""
                }`}
                onClick={onToggleCamera}
                aria-label={activeCall.isCameraOff ? "Kamerayı aç" : "Kamerayı kapat"}
                aria-pressed={activeCall.isCameraOff}
              >
                <i
                  className={`bi ${
                    activeCall.isCameraOff
                      ? "bi-camera-video-off-fill"
                      : "bi-camera-video-fill"
                  } fs-5`}
                  aria-hidden="true"
                />
                <span className="d-none d-sm-inline">
                  {activeCall.isCameraOff ? "Kamerayı Aç" : "Kamerayı Kapat"}
                </span>
              </button>
            ) : null}

            <button
              type="button"
              className="rl-call-ctrl-btn rl-call-ctrl-btn-end"
              onClick={onEndCurrentCall}
              aria-label="Aramayı sonlandır"
            >
              <i className="bi bi-telephone-x-fill fs-5" aria-hidden="true" />
              <span>Sonlandır</span>
            </button>
          </div>
        </div>
      </div>
    </>
  );
}
