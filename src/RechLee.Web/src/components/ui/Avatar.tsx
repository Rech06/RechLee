"use client";

import { useState } from "react";
import { getInitials } from "@/lib/utils/format";
import { isSafeMediaUrl } from "@/lib/utils/media";

interface AvatarProps {
  src: string | null | undefined;
  displayName: string;
  userName?: string;
  size?: "sm" | "md" | "lg";
  className?: string;
}

const SIZE_CLASS: Record<"sm" | "md" | "lg", string> = {
  sm: "rl-avatar-sm",
  md: "rl-avatar-md",
  lg: "rl-avatar-lg",
};

export function Avatar({
  src,
  displayName,
  userName,
  size = "md",
  className = "",
}: AvatarProps) {
  const [failedSrc, setFailedSrc] = useState<string | null>(null);
  const validSrc = isSafeMediaUrl(src) && src !== failedSrc ? src : null;

  return (
    <span className={`rl-avatar ${SIZE_CLASS[size]} ${className}`.trim()}>
      {validSrc ? (
        <img
          src={validSrc}
          alt={`${displayName || userName || "Kullanıcı"} profil fotoğrafı`}
          className="rl-media-cover"
          onError={() => setFailedSrc(validSrc)}
        />
      ) : (
        <span aria-hidden="true">{getInitials(displayName, userName)}</span>
      )}
    </span>
  );
}
