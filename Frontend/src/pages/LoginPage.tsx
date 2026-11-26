import { useState, type FormEvent } from "react";
import { Navigate, useLocation } from "react-router";
import { useAuth } from "../auth/AuthContext";

export function LoginPage() {
  const { user, login, register } = useAuth();
  const location = useLocation();
  const [mode, setMode] = useState<"login" | "register">("login");
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);

  // Only ever return to a page inside this app.
  const from = (location.state as { from?: string } | null)?.from;
  if (user) return <Navigate to={from?.startsWith("/") ? from : "/"} replace />;

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    const email = String(form.get("email"));
    const password = String(form.get("password"));

    setBusy(true);
    setError(undefined);
    try {
      if (mode === "login") await login(email, password);
      else await register(email, String(form.get("displayName")), password);
    } catch (cause) {
      setError((cause as Error).message);
      setBusy(false);
    }
  }

  return (
    <div className="container auth">
      <h1>{mode === "login" ? "Tekrar hoş geldin" : "Aramıza katıl"}</h1>
      <div className="tabs" role="tablist">
        <button role="tab" aria-selected={mode === "login"} onClick={() => { setMode("login"); setError(undefined); }}>Giriş yap</button>
        <button role="tab" aria-selected={mode === "register"} onClick={() => { setMode("register"); setError(undefined); }}>Kayıt ol</button>
      </div>
      <form className="panel" onSubmit={submit}>
        {mode === "register" && (
          <label className="field">
            Ad Soyad
            <input name="displayName" autoComplete="name" minLength={2} maxLength={80} required />
          </label>
        )}
        <label className="field">
          E-posta
          <input name="email" type="email" autoComplete="email" maxLength={200} required />
        </label>
        <label className="field">
          Şifre
          <input
            name="password"
            type="password"
            autoComplete={mode === "login" ? "current-password" : "new-password"}
            minLength={mode === "register" ? 8 : 1}
            maxLength={100}
            required
          />
          {mode === "register" && <small className="muted">En az 8 karakter.</small>}
        </label>
        {error && <p className="alert" role="alert">{error}</p>}
        <button className="button button--wide" disabled={busy}>
          {busy ? "Lütfen bekleyin…" : mode === "login" ? "Giriş yap" : "Hesap oluştur"}
        </button>
      </form>
    </div>
  );
}
