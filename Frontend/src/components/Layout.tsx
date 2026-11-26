import { useEffect, type ReactNode } from "react";
import { Link, NavLink, useLocation } from "react-router";
import { useAuth } from "../auth/AuthContext";

export function Layout({ children }: { children: ReactNode }) {
  const { user, logout } = useAuth();
  const { pathname } = useLocation();

  // Block body on purpose: newer browsers return a promise from scrollTo, and React would
  // treat a returned value as the effect's cleanup function.
  useEffect(() => {
    window.scrollTo(0, 0);
  }, [pathname]);

  return (
    <>
      <header className="topbar">
        <div className="container topbar__inner">
          <Link to="/" className="brand">
            <svg viewBox="0 0 32 20" aria-hidden="true">
              <path d="M2 8c8-6 20-6 28 0" />
              <circle cx="8" cy="15" r="2.4" />
              <circle cx="16" cy="16.5" r="2.4" />
              <circle cx="24" cy="15" r="2.4" />
            </svg>
            Perde
          </Link>
          <nav className="nav">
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
            <Link to="/giris" state={{ from: pathname }} className="button button--small">Giriş yap</Link>
          )}
        </div>
      </header>
      <main>{children}</main>
      <footer className="footer">
        <div className="container">
          Perde bir gösterim projesidir. Filmler kurgusaldır, ödemeler simüle edilir ve gerçek para çekilmez.
        </div>
      </footer>
    </>
  );
}
