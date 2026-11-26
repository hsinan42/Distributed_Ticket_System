import type { ReactNode } from "react";
import { Link, Navigate, useLocation } from "react-router";
import { useAuth } from "../auth/AuthContext";

export function Loading({ label = "Yükleniyor…" }: { label?: string }) {
  return (
    <div className="state" role="status">
      <span className="spinner" aria-hidden="true" />
      {label}
    </div>
  );
}

export function ErrorState({ error, onRetry }: { error: Error; onRetry?: () => void }) {
  return (
    <div className="state" role="alert">
      <p>{error.message}</p>
      <div className="state__actions">
        {onRetry && <button className="button" onClick={onRetry}>Tekrar dene</button>}
        <Link to="/" className="button button--ghost">Ana sayfa</Link>
      </div>
    </div>
  );
}

export function RequireAuth({ children, role }: { children: ReactNode; role?: "admin" }) {
  const { user } = useAuth();
  const location = useLocation();

  if (!user) return <Navigate to="/giris" replace state={{ from: location.pathname }} />;
  if (role && user.role !== role) return <Navigate to="/" replace />;

  return children;
}
