export type DesktopNotificationPermission =
  | "granted"
  | "denied"
  | "default"
  | "unsupported";

export interface DesktopNotificationOptions {
  title: string;
  body: string;
  tag?: string;
  onClick?: () => void;
}

interface LegacyWindowWithWebkitAudio extends Window {
  webkitAudioContext?: typeof AudioContext;
}

let sharedAudioContext: AudioContext | null = null;
let ringtoneActive = false;
let ringtoneIntervalId: ReturnType<typeof setInterval> | null = null;
const ringtoneTimeouts = new Set<ReturnType<typeof setTimeout>>();
const activeRingOscillators = new Set<OscillatorNode>();

function getAudioContextConstructor(): typeof AudioContext | null {
  if (typeof window === "undefined") {
    return null;
  }

  const audioWin = window as LegacyWindowWithWebkitAudio;
  return window.AudioContext ?? audioWin.webkitAudioContext ?? null;
}

function getOrCreateAudioContext(): AudioContext | null {
  const Ctor = getAudioContextConstructor();
  if (!Ctor) {
    return null;
  }

  if (sharedAudioContext && sharedAudioContext.state !== "closed") {
    return sharedAudioContext;
  }

  try {
    sharedAudioContext = new Ctor();
    return sharedAudioContext;
  } catch (err: unknown) {
    console.debug("AudioContext could not be created:", err);
    return null;
  }
}

async function ensureAudioRunning(ctx: AudioContext): Promise<boolean> {
  if (ctx.state === "running") {
    return true;
  }

  if (ctx.state === "suspended") {
    try {
      await ctx.resume();
    } catch (err: unknown) {
      console.debug("AudioContext resume blocked by autoplay policy:", err);
      return false;
    }
  }

  return (ctx.state as AudioContextState) === "running";
}

function scheduleTone(
  ctx: AudioContext,
  frequencyHz: number,
  startOffsetSec: number,
  durationSec: number,
  peakGain: number,
  waveType: OscillatorType,
  trackForRingtone: boolean,
): void {
  const startTime = ctx.currentTime + startOffsetSec;
  const endTime = startTime + durationSec;

  const oscillator = ctx.createOscillator();
  const gainNode = ctx.createGain();

  oscillator.type = waveType;
  oscillator.frequency.setValueAtTime(frequencyHz, startTime);

  gainNode.gain.setValueAtTime(0.0001, startTime);
  gainNode.gain.exponentialRampToValueAtTime(
    peakGain,
    startTime + Math.min(0.02, durationSec * 0.25),
  );
  gainNode.gain.exponentialRampToValueAtTime(0.0001, endTime);

  oscillator.connect(gainNode);
  gainNode.connect(ctx.destination);

  if (trackForRingtone) {
    activeRingOscillators.add(oscillator);
  }

  oscillator.onended = () => {
    if (trackForRingtone) {
      activeRingOscillators.delete(oscillator);
    }
    try {
      oscillator.disconnect();
      gainNode.disconnect();
    } catch (err: unknown) {
      console.debug("Audio node disconnect warning:", err);
    }
  };

  oscillator.start(startTime);
  oscillator.stop(endTime + 0.01);
}

async function playNotificationChimeAsync(): Promise<void> {
  const ctx = getOrCreateAudioContext();
  if (!ctx) {
    return;
  }

  const running = await ensureAudioRunning(ctx);
  if (!running) {
    return;
  }

  // Yumuşak çift nota (D5 -> A5)
  scheduleTone(ctx, 587.33, 0, 0.12, 0.075, "sine", false);
  scheduleTone(ctx, 880.0, 0.11, 0.2, 0.085, "sine", false);
}

/**
 * Yeni mesaj geldiğinde harici ses dosyası gerektirmeden yumuşak çift nota çalar.
 * Tarayıcı autoplay engellerse hatayı sessizce yakalar.
 */
export function playNotificationChime(): void {
  if (typeof window === "undefined") {
    return;
  }

  try {
    void playNotificationChimeAsync().catch((err: unknown) => {
      console.debug("Notification chime playback skipped:", err);
    });
  } catch (err: unknown) {
    console.debug("Notification chime error:", err);
  }
}

async function playRingCycleAsync(): Promise<void> {
  if (!ringtoneActive) {
    return;
  }

  const ctx = getOrCreateAudioContext();
  if (!ctx) {
    return;
  }

  const running = await ensureAudioRunning(ctx);
  if (!running || !ringtoneActive) {
    return;
  }

  // İlk zil darbesi
  scheduleTone(ctx, 659.25, 0, 0.22, 0.07, "sine", true);
  scheduleTone(ctx, 830.61, 0, 0.22, 0.045, "triangle", true);

  // Kısa aradan sonra ikinci zil darbesi
  const secondPulseTimer = setTimeout(() => {
    ringtoneTimeouts.delete(secondPulseTimer);
    if (!ringtoneActive) {
      return;
    }

    try {
      scheduleTone(ctx, 659.25, 0, 0.24, 0.07, "sine", true);
      scheduleTone(ctx, 830.61, 0, 0.24, 0.045, "triangle", true);
    } catch (err: unknown) {
      console.debug("Ringtone second pulse skipped:", err);
    }
  }, 320);

  ringtoneTimeouts.add(secondPulseTimer);
}

/**
 * Gelen arama için periyodik Web Audio zil sesi döngüsü başlatır.
 */
export function startRingtone(): void {
  if (typeof window === "undefined") {
    return;
  }

  stopRingtone();
  ringtoneActive = true;

  const triggerCycle = () => {
    if (!ringtoneActive) {
      return;
    }
    try {
      void playRingCycleAsync().catch((err: unknown) => {
        console.debug("Ringtone cycle skipped:", err);
      });
    } catch (err: unknown) {
      console.debug("Ringtone error:", err);
    }
  };

  triggerCycle();
  ringtoneIntervalId = setInterval(triggerCycle, 2200);
}

/**
 * Devam eden gelen arama zil sesini ve tüm aktif zamanlayıcı/oscillator kaynaklarını temizler.
 */
export function stopRingtone(): void {
  ringtoneActive = false;

  if (ringtoneIntervalId !== null) {
    clearInterval(ringtoneIntervalId);
    ringtoneIntervalId = null;
  }

  for (const timerId of ringtoneTimeouts) {
    clearTimeout(timerId);
  }
  ringtoneTimeouts.clear();

  for (const oscillator of activeRingOscillators) {
    try {
      oscillator.stop();
      oscillator.disconnect();
    } catch (err: unknown) {
      console.debug("Ringtone oscillator cleanup warning:", err);
    }
  }
  activeRingOscillators.clear();
}

export function getDesktopNotificationPermission(): DesktopNotificationPermission {
  if (typeof window === "undefined" || !("Notification" in window)) {
    return "unsupported";
  }

  return window.Notification.permission;
}

export async function requestDesktopNotificationPermission(): Promise<DesktopNotificationPermission> {
  if (typeof window === "undefined" || !("Notification" in window)) {
    return "unsupported";
  }

  if (window.Notification.permission !== "default") {
    return window.Notification.permission;
  }

  try {
    return await window.Notification.requestPermission();
  } catch (err: unknown) {
    console.debug("Desktop notification permission request failed:", err);
    return getDesktopNotificationPermission();
  }
}

/**
 * İzin verilmiş ve sekme arka plandaysa tarayıcı masaüstü bildirimi gösterir.
 */
export function showDesktopNotification({
  title,
  body,
  tag,
  onClick,
}: DesktopNotificationOptions): void {
  if (
    typeof window === "undefined" ||
    typeof document === "undefined" ||
    !("Notification" in window)
  ) {
    return;
  }

  if (
    window.Notification.permission !== "granted" ||
    document.visibilityState === "visible"
  ) {
    return;
  }

  try {
    const notification = new window.Notification(title, {
      body,
      ...(tag ? { tag } : {}),
    });

    notification.onclick = () => {
      try {
        window.focus();
      } catch (err: unknown) {
        console.debug("Window focus on notification click failed:", err);
      }

      notification.close();
      onClick?.();
    };
  } catch (err: unknown) {
    console.debug("Desktop notification could not be shown:", err);
  }
}
