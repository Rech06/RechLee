"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useState, type FormEvent } from "react";
import { useAuth } from "@/components/providers/AuthProvider";
import { useToast } from "@/components/providers/ToastProvider";
import { ApiError, getErrorMessage, getFieldError } from "@/lib/api/client";

export default function RegisterPage() {
  const router = useRouter();
  const { user, isLoading: isAuthLoading, register } = useAuth();
  const { showToast } = useToast();

  const [userName, setUserName] = useState("");
  const [email, setEmail] = useState("");
  const [displayName, setDisplayName] = useState("");
  const [password, setPassword] = useState("");
  const [showPassword, setShowPassword] = useState(false);

  const [isSubmitting, setIsSubmitting] = useState(false);
  const [generalError, setGeneralError] = useState<string | null>(null);
  const [fieldErrors, setFieldErrors] = useState<Record<string, string[]>>({});

  useEffect(() => {
    if (!isAuthLoading && user) {
      router.replace("/");
    }
  }, [isAuthLoading, router, user]);

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setGeneralError(null);
    setFieldErrors({});

    const nextFieldErrors: Record<string, string[]> = {};
    if (userName.trim().length < 3) {
      nextFieldErrors.userName = ["Kullanıcı adı en az 3 karakter olmalıdır."];
    }
    if (email.trim().length === 0) {
      nextFieldErrors.email = ["E-posta adresi boş olamaz."];
    }
    if (displayName.trim().length === 0) {
      nextFieldErrors.displayName = ["Görünen ad boş olamaz."];
    }
    if (password.length < 8) {
      nextFieldErrors.password = ["Parola en az 8 karakter olmalıdır."];
    }

    if (Object.keys(nextFieldErrors).length > 0) {
      setFieldErrors(nextFieldErrors);
      return;
    }

    setIsSubmitting(true);
    try {
      const created = await register({
        userName: userName.trim(),
        email: email.trim(),
        displayName: displayName.trim(),
        password,
      });
      showToast(`RechLee'ye hoş geldin, @${created.userName}!`, "success");
      router.push("/");
    } catch (err: unknown) {
      if (err instanceof ApiError) {
        if (err.problem.errors) {
          setFieldErrors(err.problem.errors);
        }
        setGeneralError(err.problem.detail ?? err.problem.title ?? err.message);
      } else {
        setGeneralError(getErrorMessage(err, "Kayıt işlemi başarısız oldu."));
      }
    } finally {
      setIsSubmitting(false);
    }
  };

  const userNameError = getFieldError(fieldErrors, "userName");
  const emailError = getFieldError(fieldErrors, "email");
  const displayNameError = getFieldError(fieldErrors, "displayName");
  const passwordError = getFieldError(fieldErrors, "password");

  return (
    <div className="min-vh-100 d-flex align-items-center justify-content-center p-3">
      <div className="rl-card p-4 p-md-5 rl-auth-card">
        <div className="text-center mb-4">
          <Link href="/" className="rl-brand-mark justify-content-center mb-2">
            <span className="rl-brand-badge" aria-hidden="true">
              R
            </span>
            <span>RechLee</span>
          </Link>
          <h1 className="h4 fw-bold mb-1">Yeni Hesap Oluştur</h1>
          <p className="text-secondary small mb-0">
            Dikey Reels ve fotoğraflarını toplulukla paylaşmaya başla.
          </p>
        </div>

        {generalError ? (
          <div className="alert alert-danger small py-2 mb-3" role="alert">
            {generalError}
          </div>
        ) : null}

        <form onSubmit={(e) => void handleSubmit(e)} noValidate>
          <div className="mb-3">
            <label htmlFor="registerUserName" className="form-label small fw-semibold">
              Kullanıcı Adı
            </label>
            <input
              id="registerUserName"
              type="text"
              autoComplete="username"
              maxLength={50}
              className={`form-control rl-input ${userNameError ? "is-invalid" : ""}`}
              placeholder="ornek_yaratici"
              value={userName}
              onChange={(e) => {
                setUserName(e.target.value);
                setGeneralError(null);
              }}
              disabled={isSubmitting}
              required
            />
            {userNameError ? (
              <div className="invalid-feedback">{userNameError}</div>
            ) : (
              <div className="form-text text-secondary small">
                3-50 karakter; harf, rakam, &apos;.&apos;, &apos;_&apos; veya &apos;-&apos;.
              </div>
            )}
          </div>

          <div className="mb-3">
            <label htmlFor="registerEmail" className="form-label small fw-semibold">
              E-posta
            </label>
            <input
              id="registerEmail"
              type="email"
              autoComplete="email"
              maxLength={256}
              className={`form-control rl-input ${emailError ? "is-invalid" : ""}`}
              placeholder="ad@ornek.com"
              value={email}
              onChange={(e) => {
                setEmail(e.target.value);
                setGeneralError(null);
              }}
              disabled={isSubmitting}
              required
            />
            {emailError ? (
              <div className="invalid-feedback">{emailError}</div>
            ) : null}
          </div>

          <div className="mb-3">
            <label htmlFor="registerDisplayName" className="form-label small fw-semibold">
              Görünen Ad
            </label>
            <input
              id="registerDisplayName"
              type="text"
              autoComplete="name"
              maxLength={100}
              className={`form-control rl-input ${displayNameError ? "is-invalid" : ""}`}
              placeholder="Ad Soyad"
              value={displayName}
              onChange={(e) => {
                setDisplayName(e.target.value);
                setGeneralError(null);
              }}
              disabled={isSubmitting}
              required
            />
            {displayNameError ? (
              <div className="invalid-feedback">{displayNameError}</div>
            ) : null}
          </div>

          <div className="mb-4">
            <label htmlFor="registerPassword" className="form-label small fw-semibold">
              Parola
            </label>
            <div className="input-group">
              <input
                id="registerPassword"
                type={showPassword ? "text" : "password"}
                autoComplete="new-password"
                maxLength={128}
                className={`form-control rl-input ${passwordError ? "is-invalid" : ""}`}
                placeholder="En az 8 karakter"
                value={password}
                onChange={(e) => {
                  setPassword(e.target.value);
                  setGeneralError(null);
                }}
                disabled={isSubmitting}
                required
              />
              <button
                type="button"
                className="btn btn-outline-secondary rl-btn-touch-square"
                onClick={() => setShowPassword((prev) => !prev)}
                aria-label={showPassword ? "Parolayı gizle" : "Parolayı göster"}
              >
                <i
                  className={`bi ${showPassword ? "bi-eye-slash" : "bi-eye"}`}
                  aria-hidden="true"
                />
              </button>
              {passwordError ? (
                <div className="invalid-feedback d-block">{passwordError}</div>
              ) : null}
            </div>
            <div className="form-text text-secondary small">
              En az 8 karakter, büyük/küçük harf, rakam ve özel karakter içermelidir.
            </div>
          </div>

          <button
            type="submit"
            className="btn rl-btn-accent w-100 mb-3"
            disabled={isSubmitting}
          >
            {isSubmitting ? (
              <>
                <span
                  className="spinner-border spinner-border-sm me-2"
                  aria-hidden="true"
                />
                Hesap Oluşturuluyor...
              </>
            ) : (
              "Kayıt Ol"
            )}
          </button>
        </form>

        <div className="text-center small text-secondary">
          Zaten hesabın var mı?{" "}
          <Link href="/login" className="text-info fw-semibold text-decoration-none">
            Giriş Yap
          </Link>
        </div>
      </div>
    </div>
  );
}
