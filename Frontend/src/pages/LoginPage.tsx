import { useState, type FormEvent } from "react";
import { Link, Navigate, useLocation } from "react-router";
import { useAuth } from "../auth/AuthContext";
import { BookingSteps } from "../components/BookingSummary";
import { Icon } from "../components/Icon";

export function LoginPage() {
  const { user, login, register } = useAuth();
  const location = useLocation();
  const [mode, setMode] = useState<"login" | "register">("login");
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);
  const [passwordVisible, setPasswordVisible] = useState(false);

  // Only ever return to a page inside this app.
  const from = (location.state as { from?: string } | null)?.from;
  const returnTo = from && /^\/(?![\/\\])/.test(from) && from !== "/giris" ? from : "/";
  const booking = returnTo.startsWith("/seans/");
  if (user) return <Navigate to={returnTo} replace />;

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (busy) return;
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
      {booking && <><Link to={returnTo} className="back"><Icon name="back" /> Koltuk seçimine dön</Link><BookingSteps current="Giriş" /></>}
      {booking && <p className="notice auth__notice"><Icon name="ticket" /> Seçiminiz bu oturumda saklanır. Girişten sonra müsait koltuklarla devam edebilirsiniz.</p>}
      <h1>{mode === "login" ? "Nocturne’e hoş geldiniz" : "Nocturne’e katılın"}</h1>
      <p className="muted">{mode === "login" ? "Koltuk seçiminize devam edin ve biletlerinizi görüntüleyin." : "Biletlerinizi tek bir hesapta toplayın."}</p>
      <div className="tabs" role="group" aria-label="Hesap işlemi">
        <button type="button" aria-pressed={mode === "login"} disabled={busy} onClick={() => { setMode("login"); setError(undefined); setPasswordVisible(false); }}>Giriş yap</button>
        <button type="button" aria-pressed={mode === "register"} disabled={busy} onClick={() => { setMode("register"); setError(undefined); setPasswordVisible(false); }}>Kayıt ol</button>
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
        <div className="field">
          <label htmlFor="auth-password">Şifre</label>
          <div className="password">
            <input
              id="auth-password"
              name="password"
              type={passwordVisible ? "text" : "password"}
              autoComplete={mode === "login" ? "current-password" : "new-password"}
              minLength={mode === "register" ? 8 : 1}
              maxLength={100}
              required
            />
            <button type="button" onClick={() => setPasswordVisible(!passwordVisible)}>{passwordVisible ? "Gizle" : "Göster"}</button>
          </div>
          {mode === "register" && <small className="muted">En az 8 karakter.</small>}
        </div>
        {error && <p className="alert" role="alert">{error}</p>}
        <button className="button button--wide" disabled={busy}>
          {busy ? "Lütfen bekleyin…" : mode === "login" ? booking ? "Giriş yap ve koltuklara dön" : "Giriş yap" : "Hesap oluştur"}
          <Icon name="arrow" />
        </button>
      </form>
    </div>
  );
}
