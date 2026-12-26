"use client";

import { useEffect, useRef, useState, type ChangeEvent, type FormEvent } from "react";
import { useToast } from "@/components/providers/ToastProvider";
import { Avatar } from "@/components/ui/Avatar";
import {
  ApiError,
  getErrorMessage,
  getFieldError,
  usersApi,
} from "@/lib/api/client";
import { validateAvatarFile } from "@/lib/utils/media";
import type { UserProfileDto } from "@/types/api";

interface EditProfileModalProps {
  profile: UserProfileDto;
  isOpen: boolean;
  onClose: () => void;
  onProfileUpdated: (updated: UserProfileDto) => void;
}

export function EditProfileModal({
  profile,
  isOpen,
  onClose,
  onProfileUpdated,
}: EditProfileModalProps) {
  const { showToast } = useToast();
  const avatarInputRef = useRef<HTMLInputElement | null>(null);

  const [userName, setUserName] = useState(profile.userName);
  const [displayName, setDisplayName] = useState(profile.displayName);
  const [bio, setBio] = useState(profile.bio ?? "");

  const [avatarFile, setAvatarFile] = useState<File | null>(null);
  const [avatarPreviewUrl, setAvatarPreviewUrl] = useState<string | null>(null);
  const [avatarError, setAvatarError] = useState<string | null>(null);
  const [isUploadingAvatar, setIsUploadingAvatar] = useState(false);

  const [isSavingProfile, setIsSavingProfile] = useState(false);
  const [generalError, setGeneralError] = useState<string | null>(null);
  const [fieldErrors, setFieldErrors] = useState<Record<string, string[]>>({});

  useEffect(() => {
    if (!isOpen) {
      return;
    }
    setUserName(profile.userName);
    setDisplayName(profile.displayName);
    setBio(profile.bio ?? "");
    setAvatarFile(null);
    setAvatarPreviewUrl(null);
    setAvatarError(null);
    setGeneralError(null);
    setFieldErrors({});
  }, [isOpen, profile]);

  useEffect(() => {
    return () => {
      if (avatarPreviewUrl) {
        URL.revokeObjectURL(avatarPreviewUrl);
      }
    };
  }, [avatarPreviewUrl]);

  useEffect(() => {
    if (!isOpen) {
      return;
    }
    const onKeyDown = (e: KeyboardEvent) => {
      if (e.key === "Escape" && !isSavingProfile && !isUploadingAvatar) {
        onClose();
      }
    };
    window.addEventListener("keydown", onKeyDown);
    return () => window.removeEventListener("keydown", onKeyDown);
  }, [isOpen, isSavingProfile, isUploadingAvatar, onClose]);

  if (!isOpen) {
    return null;
  }

  const handleAvatarSelected = (event: ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0];
    setAvatarError(null);

    if (!file) {
      return;
    }

    const validationError = validateAvatarFile(file);
    if (validationError) {
      setAvatarError(validationError);
      event.target.value = "";
      return;
    }

    if (avatarPreviewUrl) {
      URL.revokeObjectURL(avatarPreviewUrl);
    }

    setAvatarFile(file);
    setAvatarPreviewUrl(URL.createObjectURL(file));
  };

  const handleUploadAvatar = async () => {
    if (!avatarFile) {
      return;
    }

    setIsUploadingAvatar(true);
    setAvatarError(null);
    try {
      const updated = await usersApi.updateAvatar(avatarFile);
      onProfileUpdated(updated);
      setAvatarFile(null);
      if (avatarPreviewUrl) {
        URL.revokeObjectURL(avatarPreviewUrl);
      }
      setAvatarPreviewUrl(null);
      if (avatarInputRef.current) {
        avatarInputRef.current.value = "";
      }
      showToast("Profil fotoğrafı güncellendi.", "success");
    } catch (err: unknown) {
      if (err instanceof ApiError) {
        const fileMsg = getFieldError(err.problem.errors, "file");
        setAvatarError(fileMsg ?? err.problem.detail ?? err.message);
      } else {
        setAvatarError(getErrorMessage(err, "Profil fotoğrafı yüklenemedi."));
      }
    } finally {
      setIsUploadingAvatar(false);
    }
  };

  const handleSaveProfile = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setGeneralError(null);
    setFieldErrors({});

    setIsSavingProfile(true);
    try {
      const updated = await usersApi.updateProfile({
        userName: userName.trim(),
        displayName: displayName.trim(),
        bio: bio.trim().length > 0 ? bio.trim() : null,
      });
      onProfileUpdated(updated);
      showToast("Profil bilgileri güncellendi.", "success");
      onClose();
    } catch (err: unknown) {
      if (err instanceof ApiError) {
        if (err.problem.errors) {
          setFieldErrors(err.problem.errors);
        }
        setGeneralError(err.problem.detail ?? err.problem.title ?? err.message);
      } else {
        setGeneralError(getErrorMessage(err, "Profil güncellenemedi."));
      }
    } finally {
      setIsSavingProfile(false);
    }
  };

  const userNameError = getFieldError(fieldErrors, "userName");
  const displayNameError = getFieldError(fieldErrors, "displayName");
  const bioError = getFieldError(fieldErrors, "bio");

  return (
    <>
      <div
        className="rl-backdrop"
        onClick={() =>
          !isSavingProfile && !isUploadingAvatar ? onClose() : undefined
        }
        aria-hidden="true"
      />
      <div
        className="rl-modal-dialog-wrap"
        role="dialog"
        aria-modal="true"
        aria-label="Profili Düzenle"
      >
        <div className="rl-modal-panel">
          <header className="d-flex align-items-center justify-content-between px-3 py-2 border-bottom border-secondary-subtle">
            <h2 className="h6 fw-bold mb-0">Profili Düzenle</h2>
            <button
              type="button"
              className="rl-icon-btn text-secondary"
              onClick={onClose}
              disabled={isSavingProfile || isUploadingAvatar}
              aria-label="Düzenleme penceresini kapat"
            >
              <i className="bi bi-x-lg" aria-hidden="true" />
            </button>
          </header>

          <div className="p-3 p-md-4 rl-scroll-area">
            {/* Avatar Güncelleme Bölümü */}
            <div className="rl-surface-elevated rounded-3 p-3 mb-4">
              <div className="d-flex align-items-center gap-3 flex-wrap">
                <Avatar
                  src={avatarPreviewUrl ?? profile.avatarUrl}
                  displayName={displayName || profile.displayName}
                  userName={userName || profile.userName}
                  size="lg"
                />

                <div className="flex-grow-1 min-w-0">
                  <div className="fw-semibold small mb-1">Profil Fotoğrafı</div>
                  <p className="text-secondary small mb-2">
                    JPG, PNG veya WebP · En fazla 5 MB
                  </p>
                  <input
                    ref={avatarInputRef}
                    type="file"
                    accept=".jpg,.jpeg,.png,.webp,image/jpeg,image/png,image/webp"
                    className="d-none"
                    onChange={handleAvatarSelected}
                    disabled={isUploadingAvatar}
                  />
                  <div className="d-flex flex-wrap gap-2">
                    <button
                      type="button"
                      className="btn btn-outline-light btn-sm rl-btn-touch"
                      onClick={() => avatarInputRef.current?.click()}
                      disabled={isUploadingAvatar}
                    >
                      Fotoğraf Seç
                    </button>
                    {avatarFile ? (
                      <button
                        type="button"
                        className="btn rl-btn-accent btn-sm px-3"
                        onClick={() => void handleUploadAvatar()}
                        disabled={isUploadingAvatar}
                      >
                        {isUploadingAvatar ? "Yükleniyor..." : "Avatarı Kaydet"}
                      </button>
                    ) : null}
                  </div>
                </div>
              </div>

              {avatarError ? (
                <div className="text-danger small mt-2">{avatarError}</div>
              ) : null}
            </div>

            {/* Profil Bilgileri Formu */}
            {generalError ? (
              <div className="alert alert-danger small py-2 mb-3" role="alert">
                {generalError}
              </div>
            ) : null}

            <form onSubmit={(e) => void handleSaveProfile(e)} noValidate>
              <div className="mb-3">
                <label htmlFor="editUserName" className="form-label small fw-semibold">
                  Kullanıcı Adı
                </label>
                <input
                  id="editUserName"
                  type="text"
                  maxLength={50}
                  className={`form-control rl-input ${userNameError ? "is-invalid" : ""}`}
                  value={userName}
                  onChange={(e) => setUserName(e.target.value)}
                  disabled={isSavingProfile}
                  required
                />
                {userNameError ? (
                  <div className="invalid-feedback">{userNameError}</div>
                ) : null}
              </div>

              <div className="mb-3">
                <label
                  htmlFor="editDisplayName"
                  className="form-label small fw-semibold"
                >
                  Görünen Ad
                </label>
                <input
                  id="editDisplayName"
                  type="text"
                  maxLength={100}
                  className={`form-control rl-input ${displayNameError ? "is-invalid" : ""}`}
                  value={displayName}
                  onChange={(e) => setDisplayName(e.target.value)}
                  disabled={isSavingProfile}
                  required
                />
                {displayNameError ? (
                  <div className="invalid-feedback">{displayNameError}</div>
                ) : null}
              </div>

              <div className="mb-4">
                <div className="d-flex justify-content-between align-items-center mb-1">
                  <label htmlFor="editBio" className="form-label small fw-semibold mb-0">
                    Biyografi
                  </label>
                  <span className="small text-secondary">{bio.length} / 500</span>
                </div>
                <textarea
                  id="editBio"
                  rows={3}
                  maxLength={500}
                  className={`form-control rl-input ${bioError ? "is-invalid" : ""}`}
                  placeholder="Kendinden bahset..."
                  value={bio}
                  onChange={(e) => setBio(e.target.value)}
                  disabled={isSavingProfile}
                />
                {bioError ? <div className="invalid-feedback">{bioError}</div> : null}
              </div>

              <div className="d-flex justify-content-end gap-2">
                <button
                  type="button"
                  className="btn btn-outline-secondary rl-btn-touch"
                  onClick={onClose}
                  disabled={isSavingProfile || isUploadingAvatar}
                >
                  Kapat
                </button>
                <button
                  type="submit"
                  className="btn rl-btn-accent px-4"
                  disabled={isSavingProfile || isUploadingAvatar}
                >
                  {isSavingProfile ? "Kaydediliyor..." : "Değişiklikleri Kaydet"}
                </button>
              </div>
            </form>
          </div>
        </div>
      </div>
    </>
  );
}
