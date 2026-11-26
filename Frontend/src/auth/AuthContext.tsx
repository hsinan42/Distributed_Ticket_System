import { createContext, useCallback, useContext, useMemo, useState, type ReactNode } from "react";
import { api, configureAuth } from "../api/client";
import type { AuthResult, User } from "../api/types";

const storageKey = "perde.session";

function readSession(): AuthResult | null {
  try {
    const session = JSON.parse(localStorage.getItem(storageKey) ?? "null") as AuthResult | null;
    return session && new Date(session.expiresAt) > new Date() ? session : null;
  } catch {
    return null;
  }
}

function writeSession(session: AuthResult | null) {
  try {
    if (session) localStorage.setItem(storageKey, JSON.stringify(session));
    else localStorage.removeItem(storageKey);
  } catch {
    // Private browsing: the session simply lasts until the page is closed.
  }
}

interface AuthValue {
  user: User | null;
  login: (email: string, password: string) => Promise<void>;
  register: (email: string, displayName: string, password: string) => Promise<void>;
  logout: () => void;
}

const AuthContext = createContext<AuthValue | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<AuthResult | null>(readSession);

  const store = useCallback((next: AuthResult | null) => {
    writeSession(next);
    setSession(next);
  }, []);

  // Set during render so that requests made by child effects already carry the token.
  configureAuth(session?.token ?? null, () => store(null));

  const value = useMemo<AuthValue>(
    () => ({
      user: session?.user ?? null,
      login: async (email, password) => store(await api.login(email, password)),
      register: async (email, name, password) => store(await api.register(email, name, password)),
      logout: () => store(null),
    }),
    [session, store],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth() {
  const value = useContext(AuthContext);
  if (!value) throw new Error("useAuth must be used inside AuthProvider.");
  return value;
}
