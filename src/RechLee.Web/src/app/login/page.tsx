"use client";

import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { Suspense, useEffect, useState, type FormEvent } from "react";
import { useAuth } from "@/components/providers/AuthProvider";
import { useToast } from "@/components/providers/ToastProvider";
import { ApiError, getErrorMessage, getFieldError } from "@/lib/api/client";
import { resolveSafeNextPath } from "@/lib/utils/format";

function LoginFormContent() {
  const router = useRouter();
  const searchParams = useSearchParams();
  const nextPath = resolveSafeNextPath(searchParams.get("next"));

  const { user, isLoading: isAuthLoading, login } = useAuth();
  const { showToast } = useToast();

  const [emailOrUserName, setEmailOrUserName] = useState("");
  const [password, setPassword] = useState("");
  const [showPassword, setShowPassword] = useState(false);

  const [isSubmitting, setIsSubmitting] = useState(false);
  const [generalError, setGeneralError] = useState<string | null>(null);
  const [fieldErrors, setFieldErrors] = useState<Record<string, string[]>>({});

  useEffect(() => {
    if (!isAuthLoading && user) {
      router.replace(nextPath);
    }
  }, [isAuthLoading, nextPath, router, user]);

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setGeneralError(null);
    setFieldErrors({});

    const nextFieldErrors: Record<string, string[]> = {};
    if (emailOrUserName.trim().length === 0) {
      nextFieldErrors.emailOrUserName = [
        "Kullanıcı adı veya e-posta adresi boş olamaz.",
      ];
    }
    if (password.length === 0) {
      nextFieldErrors.password = ["Parola boş olamaz."];
    }

    if (Object.keys(nextFieldErrors).length > 0) {
      setFieldErrors(nextFieldErrors);
      return;
    }

    setIsSubmitting(true);
    try {
      const loggedIn = await login({
        emailOrUserName: emailOrUserName.trim(),
        password,
      });
      showToast(`Hoş geldin, @${loggedIn.userName}!`, "success");
      router.push(nextPath);
    } catch (err: unknown) {
      if (err instanceof ApiError) {
        if (err.problem.errors) {
          setFieldErrors(err.problem.errors);
        }
        setGeneralError(err.problem.detail ?? err.problem.title ?? err.message);
      } else {
        setGeneralError(getErrorMessage(err, "Giriş yapılırken hata oluştu."));
      }
    } finally {
      setIsSubmitting(false);
    }
  };

  const identifierError = getFieldError(fieldErrors, "emailOrUserName");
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
          <h1 className="h4 fw-bold mb-1">Tekrar Hoş Geldin</h1>
          <p className="text-secondary small mb-0">
            Reels akışına devam etmek için hesabına giriş yap.
          </p>
        </div>

        {generalError ? (
          <div className="alert alert-danger small py-2 mb-3" role="alert">
            {generalError}
          </div>
        ) : null}

        <form onSubmit={(e) => void handleSubmit(e)} noValidate>
          <div className="mb-3">
            <label htmlFor="loginIdentifier" className="form-label small fw-semibold">
              Kullanıcı Adı veya E-posta
            </label>
            <input
              id="loginIdentifier"
              type="text"
              autoComplete="username"
              className={`form-control rl-input ${identifierError ? "is-invalid" : ""}`}
              placeholder="ornek_kullanici veya ad@ornek.com"
              value={emailOrUserName}
              onChange={(e) => {
                setEmailOrUserName(e.target.value);
                setGeneralError(null);
              }}
              disabled={isSubmitting}
              required
            />
            {identifierError ? (
              <div className="invalid-feedback">{identifierError}</div>
            ) : null}
          </div>

          <div className="mb-4">
            <label htmlFor="loginPassword" className="form-label small fw-semibold">
              Parola
            </label>
            <div className="input-group">
              <input
                id="loginPassword"
                type={showPassword ? "text" : "password"}
                autoComplete="current-password"
                className={`form-control rl-input ${passwordError ? "is-invalid" : ""}`}
                placeholder="••••••••"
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
                Giriş Yapılıyor...
              </>
            ) : (
              "Giriş Yap"
            )}
          </button>
        </form>

        <div className="text-center small text-secondary">
          Hesabın yok mu?{" "}
          <Link href="/register" className="text-info fw-semibold text-decoration-none">
            Kayıt Ol
          </Link>
        </div>
        <div className="text-center mt-2">
          <Link href="/" className="small text-secondary text-decoration-none">
            Keşfet akışına geri dön
          </Link>
        </div>
      </div>
    </div>
  );
}

export default function LoginPage() {
  return (
    <Suspense
      fallback={
        <div className="min-vh-100 d-flex align-items-center justify-content-center p-3">
          <div className="rl-card p-4 rl-auth-card">
            <div className="rl-skeleton rl-skeleton-line-md w-50 mx-auto mb-3" />
            <div className="rl-skeleton rl-skeleton-user-pill w-100 mb-3" />
            <div className="rl-skeleton rl-skeleton-user-pill w-100" />
          </div>
        </div>
      }
    >
      <LoginFormContent />
    </Suspense>
  );
}
