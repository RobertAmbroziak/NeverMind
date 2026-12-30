import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from "react";
import { authApi } from "./authApi";
import { refreshSession, setAccessToken, setSessionExpiredHandler } from "../lib/api";
import { disablePush, syncPush } from "../push";
import { useLang } from "../i18n";
import type { AuthResponse, ProvidersResponse, UserDto } from "../lib/types";

type Status = "loading" | "anonymous" | "authenticated";

interface AuthContextValue {
  status: Status;
  user: UserDto | null;
  providers: ProvidersResponse;
  /** Stores a session returned by login / change-password / refresh. */
  applySession: (session: AuthResponse) => void;
  /** Replaces the cached profile after an edit. */
  setUser: (user: UserDto) => void;
  logout: () => Promise<void>;
}

const NO_PROVIDERS: ProvidersResponse = { google: false, facebook: false };

const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [status, setStatus] = useState<Status>("loading");
  const [user, setUserState] = useState<UserDto | null>(null);
  const [providers, setProviders] = useState<ProvidersResponse>(NO_PROVIDERS);

  const applySession = useCallback((session: AuthResponse) => {
    setAccessToken(session.accessToken);
    setUserState(session.user);
    setStatus("authenticated");
  }, []);

  const clearSession = useCallback(() => {
    setAccessToken(null);
    setUserState(null);
    setStatus("anonymous");
  }, []);

  useEffect(() => {
    setSessionExpiredHandler(clearSession);
    return () => setSessionExpiredHandler(null);
  }, [clearSession]);

  // On first load: restore the session from the refresh cookie, if there is one.
  useEffect(() => {
    let cancelled = false;
    refreshSession().then((session) => {
      if (cancelled) return;
      if (session) applySession(session);
      else clearSession();
    });
    authApi.providers().then(setProviders).catch(() => setProviders(NO_PROVIDERS));
    return () => {
      cancelled = true;
    };
  }, [applySession, clearSession]);

  const logout = useCallback(async () => {
    // Otherwise this device would keep showing reminders of the signed-out account.
    await disablePush().catch(() => {});
    try {
      await authApi.logout();
    } catch {
      // Even if the server is unreachable, drop the local session.
    }
    clearSession();
  }, [clearSession]);

  // Notifications are written by the server, so it has to know the language and (once) the time zone.
  const lang = useLang();
  const userId = user?.id;
  const zoneMissing = user !== null && user.timeZoneId === null;
  const langDiffers = user !== null && user.language !== lang;
  useEffect(() => {
    if (!zoneMissing && !langDiffers) return;
    const zone = zoneMissing ? Intl.DateTimeFormat().resolvedOptions().timeZone : null;
    authApi.setLocale(zone, lang).then(setUserState).catch(() => {});
  }, [userId, zoneMissing, langDiffers, lang]);

  useEffect(() => {
    if (userId) void syncPush().catch(() => {});
  }, [userId]);

  const value = useMemo<AuthContextValue>(() => ({
    status,
    user,
    providers,
    applySession,
    setUser: setUserState,
    logout,
  }), [status, user, providers, applySession, logout]);

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error("useAuth must be used inside AuthProvider.");
  return ctx;
}
