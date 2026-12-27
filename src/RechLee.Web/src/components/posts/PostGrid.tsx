"use client";

import { useState } from "react";
import { formatCompactCount, formatDuration } from "@/lib/utils/format";
import { isSafeMediaUrl } from "@/lib/utils/media";
import type { PostDto } from "@/types/api";

interface PostGridProps {
  posts: PostDto[];
  isReelsAspect?: boolean;
  onSelectPost: (post: PostDto) => void;
}

function PostGridTile({
  post,
  isReelsAspect,
  onSelectPost,
}: {
  post: PostDto;
  isReelsAspect: boolean;
  onSelectPost: (post: PostDto) => void;
}) {
  const [imageFailed, setImageFailed] = useState(false);

  const isVideo = post.mediaType === "ReelsVideo";
  const previewSrc = isVideo ? post.thumbnailUrl : post.mediaUrl;
  const safeSrc = isSafeMediaUrl(previewSrc) ? previewSrc : null;

  return (
    <button
      type="button"
      className={`rl-grid-tile ${isReelsAspect ? "rl-grid-tile-reels" : ""}`}
      onClick={() => onSelectPost(post)}
      aria-label={`@${post.author.userName} ${isVideo ? "Reels videosu" : "fotoğrafı"}: ${
        post.caption ?? "Gönderiyi görüntüle"
      }`}
    >
      {safeSrc && !imageFailed ? (
        <img
          src={safeSrc}
          alt={post.caption ?? `@${post.author.userName} gönderisi`}
          className="rl-media-cover"
          loading="lazy"
          onError={() => setImageFailed(true)}
        />
      ) : (
        <div className="w-100 h-100 d-flex flex-column align-items-center justify-content-center p-2 text-secondary">
          <i
            className={`bi ${isVideo ? "bi-film" : "bi-image"} fs-2 mb-1`}
            aria-hidden="true"
          />
          <span className="small text-truncate w-100 px-1">
            @{post.author.userName}
          </span>
        </div>
      )}

      <div className="rl-grid-tile-overlay d-flex flex-column justify-content-between p-2 text-white">
        <div className="d-flex justify-content-end gap-1">
          {post.audioUrl ? (
            <span
              className="badge text-bg-dark bg-opacity-75 d-inline-flex align-items-center"
              aria-label="Müzikli gönderi"
            >
              <i className="bi bi-music-note-beamed" aria-hidden="true" />
            </span>
          ) : null}
          {isVideo ? (
            <span className="badge text-bg-dark bg-opacity-75 d-inline-flex align-items-center gap-1">
              <i className="bi bi-play-fill" aria-hidden="true" />
              {post.durationSeconds ? formatDuration(post.durationSeconds) : "Reels"}
            </span>
          ) : null}
        </div>

        <div className="d-flex align-items-center gap-2 small fw-semibold">
          <span className="d-inline-flex align-items-center gap-1">
            <i className="bi bi-heart-fill" aria-hidden="true" />
            {formatCompactCount(post.stats.likeCount)}
          </span>
          <span className="d-inline-flex align-items-center gap-1">
            <i className="bi bi-chat-fill" aria-hidden="true" />
            {formatCompactCount(post.stats.commentCount)}
          </span>
        </div>
      </div>
    </button>
  );
}

export function PostGrid({
  posts,
  isReelsAspect = false,
  onSelectPost,
}: PostGridProps) {
  return (
    <div className="rl-grid-3">
      {posts.map((post) => (
        <PostGridTile
          key={post.id}
          post={post}
          isReelsAspect={isReelsAspect}
          onSelectPost={onSelectPost}
        />
      ))}
    </div>
  );
}
