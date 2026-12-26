"use client";

import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useState,
  type ReactNode,
} from "react";
import { authApi } from "@/lib/api/client";
import type { AuthUserDto, LoginPayload, RegisterPayload } from "@/types/api";

interface AuthContextValue {
  user: AuthUserDto | null;
  isLoading: boolean;
  refreshUser: () => Promise<AuthUserDto | null>;
  login: (payload: LoginPayload) => Promise<AuthUserDto>;
  register: (payload: RegisterPayload) => Promise<AuthUserDto>;
  logout: () => Promise<void>;
  updateCurrentUser: (updater: (prev: AuthUserDto | null) => AuthUserDto | null) => void;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<AuthUserDto | null>(null);
  const [isLoading, setIsLoading] = useState<boolean>(true);

  const refreshUser = useCallback(async (): Promise<AuthUserDto | null> => {
    try {
      const current = await authApi.me();
      setUser(current);
      return current;
    } catch (err: unknown) {
      console.warn("Session verification failed:", err);
      setUser(null);
      return null;
    } finally {
      setIsLoading(false);
    }
  }, []);

  useEffect(() => {
    void refreshUser();
  }, [refreshUser]);

  const login = useCallback(async (payload: LoginPayload): Promise<AuthUserDto> => {
    const loggedInUser = await authApi.login(payload);
    setUser(loggedInUser);
    return loggedInUser;
  }, []);

  const register = useCallback(async (payload: RegisterPayload): Promise<AuthUserDto> => {
    const registeredUser = await authApi.register(payload);
    setUser(registeredUser);
    return registeredUser;
  }, []);

  const logout = useCallback(async (): Promise<void> => {
    try {
      await authApi.logout();
    } finally {
      setUser(null);
    }
  }, []);

  const updateCurrentUser = useCallback(
    (updater: (prev: AuthUserDto | null) => AuthUserDto | null) => {
      setUser((prev) => updater(prev));
    },
    [],
  );

  return (
    <AuthContext.Provider
      value={{
        user,
        isLoading,
        refreshUser,
        login,
        register,
        logout,
        updateCurrentUser,
      }}
    >
      {children}
    </AuthContext.Provider>
  );
}

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) {
    throw new Error("useAuth must be used within AuthProvider");
  }
  return ctx;
}
