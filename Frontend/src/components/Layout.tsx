import { useEffect, type ReactNode } from "react";
import { Link, NavLink, useLocation } from "react-router";
import { useAuth } from "../auth/AuthContext";
import { Icon } from "./Icon";

const bookingTitles: Record<string, string> = {
  film: "Film ve seanslar",
  seans: "Koltuk seçimi",
  giris: "Giriş ve kayıt",
  odeme: "Ödeme",
  siparis: "Sipariş sonucu",
};

export function Layout({ children }: { children: ReactNode }) {
  const { user, logout } = useAuth();
  const { pathname } = useLocation();
  const page = pathname.split("/")[1];
  const bookingTitle = bookingTitles[page];

  // Block body on purpose: newer browsers return a promise from scrollTo, and React would
  // treat a returned value as the effect's cleanup function.
  useEffect(() => {
    window.scrollTo(0, 0);
  }, [pathname]);

  return (
    <>
      <a className="skip-link" href="#content">İçeriğe geç</a>
      <header className="topbar">
        <div className="container topbar__inner">
          <Link to="/" className="brand">
            <img src="/nocturne-header-logo.png" alt="Nocturne" width="1396" height="243" />
          </Link>
          <span className="topbar__context">{bookingTitle}</span>
          <nav className="nav" aria-label="Ana menü">
            <NavLink to="/" end>Vizyonda</NavLink>
            {user && <NavLink to="/biletlerim">Biletlerim</NavLink>}
            {user?.role === "admin" && <NavLink to="/yonetim">Yönetim</NavLink>}
          </nav>
          {user ? (
            <div className="account">
              <span className="account__name">{user.displayName}</span>
              <button className="button button--ghost button--small" onClick={logout}>Çıkış</button>
            </div>
          ) : (
            <Link to="/giris" state={{ from: pathname }} className="account__entry" aria-label="Giriş yap"><Icon name="user" /><span>Giriş yap</span></Link>
          )}
        </div>
      </header>
      <main id="content">{children}</main>
      <footer className="footer" data-bottom-nav={!bookingTitle}>
        <div className="container">
          <Link to="/" className="footer__name">Nocturne</Link>
          <p>Filmler kurgusaldır. Ödemeler demo amaçlıdır.</p>
        </div>
      </footer>
      {!bookingTitle && (
        <nav className="mobile-nav" aria-label="Mobil ana menü">
          <NavLink to="/" end><Icon name="film" />Vizyonda</NavLink>
          <NavLink to="/biletlerim"><Icon name="ticket" />Biletlerim</NavLink>
          {user?.role === "admin" && <NavLink to="/yonetim"><Icon name="admin" />Yönetim</NavLink>}
        </nav>
      )}
    </>
  );
}
