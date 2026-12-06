import { createContext, useContext, useEffect, useMemo, useState, type ReactNode } from "react";
import type { User } from "oidc-client-ts";
import { oidcManager } from "./oidc";
import { fromOidcError, type AppError } from "../errors/appError";

type AuthContextValue = {
  user: User | null; loading: boolean; error: AppError | null; configured: boolean;
  login: () => Promise<void>; logout: () => Promise<void>;
  getAccessToken: () => Promise<string | null>; clearSession: () => Promise<void>; dismissError: () => void;
};
const AuthContext = createContext<AuthContextValue | null>(null);
let redirectCallback: Promise<User> | null = null;

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<User | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<AppError | null>(null);
  useEffect(() => {
    const manager = oidcManager;
    if (!manager) { setLoading(false); return; }
    let active = true;
    const onUserLoaded = (next: User) => { if (active) setUser(next); };
    const onUserUnloaded = () => { if (active) setUser(null); };
    const onExpired = () => {
      if (active) { setUser(null); setError(fromOidcError("session_expired", "token-expiration")); }
      void manager.removeUser();
    };
    manager.events.addUserLoaded(onUserLoaded);
    manager.events.addUserUnloaded(onUserUnloaded);
    manager.events.addAccessTokenExpired(onExpired);
    const isCallback = window.location.pathname === "/auth/callback";
    const callbackError = new URLSearchParams(window.location.search).get("error");
    let callback = redirectCallback;
    if (isCallback && callback === null && !callbackError) {
      callback = manager.signinRedirectCallback();
      redirectCallback = callback;
      void callback.finally(() => {
        if (redirectCallback === callback) redirectCallback = null;
      });
    }
    const restore = isCallback && callbackError
      ? Promise.reject(new Error(callbackError))
      : callback !== null ? callback.then((next) => { if (active) setUser(next); return next; })
      : manager.getUser().then((current) => { if (active) setUser(current && !current.expired ? current : null); return current as User; });
    void restore.then(() => {
      if (active && isCallback) window.history.replaceState({}, document.title, "/");
    }).catch(() => {
      if (active) setError(fromOidcError(callbackError, isCallback ? "oidc-callback" : "session-restore"));
      if (isCallback) window.history.replaceState({}, document.title, "/");
    }).finally(() => { if (active) setLoading(false); });
    return () => {
      active = false;
      manager.events.removeUserLoaded(onUserLoaded);
      manager.events.removeUserUnloaded(onUserUnloaded);
      manager.events.removeAccessTokenExpired(onExpired);
    };
  }, []);

  const value = useMemo<AuthContextValue>(() => ({
    user, loading, error, configured: Boolean(oidcManager),
    login: async () => { if (!oidcManager) return; setError(null); try { await oidcManager.signinRedirect(); } catch { setError(fromOidcError("discovery_error", "oidc-discovery-or-login")); } },
    logout: async () => {
      if (!oidcManager) return;
      try { await oidcManager.signoutRedirect(); }
      catch {
        // A redirect can fail before oidc-client-ts reaches its normal removeUser call.
        try { await oidcManager.removeUser(); } catch { /* Keep the React session closed even if storage cleanup fails. */ }
        setUser(null);
        setError(fromOidcError("logout_failure", "logout"));
      }
    },
    getAccessToken: async () => {
      if (!oidcManager) return null;
      const current = await oidcManager.getUser();
      if (!current || current.expired) { if (current) await oidcManager.removeUser(); setUser(null); return null; }
      return current.access_token;
    },
    clearSession: async () => { if (oidcManager) await oidcManager.removeUser(); setUser(null); },
    dismissError: () => setError(null)
  }), [user, loading, error]);
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}
export function useAuth(): AuthContextValue {
  const context = useContext(AuthContext);
  if (!context) throw new Error("useAuth must be used within AuthProvider.");
  return context;
}
