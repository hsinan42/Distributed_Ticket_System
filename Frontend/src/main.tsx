import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import { BrowserRouter, Link, Route, Routes } from "react-router";
import { AuthProvider } from "./auth/AuthContext";
import { Layout } from "./components/Layout";
import { RequireAuth } from "./components/Status";
import { AdminPage } from "./pages/AdminPage";
import { CheckoutPage } from "./pages/CheckoutPage";
import { HomePage } from "./pages/HomePage";
import { LoginPage } from "./pages/LoginPage";
import { MoviePage } from "./pages/MoviePage";
import { OrderPage } from "./pages/OrderPage";
import { SeatSelectionPage } from "./pages/SeatSelectionPage";
import { TicketsPage } from "./pages/TicketsPage";
import "./styles.css";

createRoot(document.getElementById("root")!).render(
  <StrictMode>
    <BrowserRouter>
      <AuthProvider>
        <Layout>
          <Routes>
            <Route path="/" element={<HomePage />} />
            <Route path="/film/:movieId" element={<MoviePage />} />
            <Route path="/seans/:showtimeId" element={<SeatSelectionPage />} />
            <Route path="/giris" element={<LoginPage />} />
            <Route path="/odeme/:holdId" element={<RequireAuth><CheckoutPage /></RequireAuth>} />
            <Route path="/siparis/:orderId" element={<RequireAuth><OrderPage /></RequireAuth>} />
            <Route path="/biletlerim" element={<RequireAuth><TicketsPage /></RequireAuth>} />
            <Route path="/yonetim" element={<RequireAuth role="admin"><AdminPage /></RequireAuth>} />
            <Route path="*" element={<div className="state"><h1>Sayfa bulunamadı</h1><Link to="/" className="button">Ana sayfa</Link></div>} />
          </Routes>
        </Layout>
      </AuthProvider>
    </BrowserRouter>
  </StrictMode>,
);
