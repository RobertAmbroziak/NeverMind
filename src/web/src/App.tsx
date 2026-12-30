import { useEffect } from "react";
import { Route, Routes, useLocation } from "react-router-dom";
import { useAuth } from "./auth/AuthContext";
import { AppShell, PublicShell } from "./components/layout/Shells";
import { FullPageSpinner } from "./components/ui/Spinner";
import { useLang } from "./i18n";
import { AiIntegrationsPage } from "./mcp/AiIntegrationsPage";
import { McpConsentPage } from "./mcp/McpConsentPage";
import { modules } from "./modules";
import { ConfirmEmailPage, ExternalLoginSuccessPage, ForgotPasswordPage, ResetPasswordPage } from "./pages/AuthFlowPages";
import { HomePage } from "./pages/HomePage";
import { LoginPage } from "./pages/LoginPage";
import { NotFoundPage } from "./pages/NotFoundPage";
import { ProfilePage } from "./pages/ProfilePage";
import { RegisterPage } from "./pages/RegisterPage";
import { SettingsPage } from "./pages/SettingsPage";
import { WelcomePage } from "./pages/WelcomePage";

export default function App() {
  const { pathname } = useLocation();
  const { status } = useAuth();
  // A new language re-mounts the pages, so every tr() call and formatter renders in it.
  const lang = useLang();

  // Each page starts at the top, the way a native app does.
  useEffect(() => {
    window.scrollTo({ top: 0, left: 0, behavior: "instant" });
  }, [pathname]);

  if (status === "loading") return <FullPageSpinner />;

  return (
    <Routes key={lang}>
      {status === "anonymous" && <Route index element={<WelcomePage />} />}
      <Route element={<AppShell />}>
        {status === "authenticated" && <Route index element={<HomePage />} />}
        {modules.map((m) => m.routes)}
        <Route path="ustawienia" element={<SettingsPage />} />
        <Route path="integracje-ai" element={<AiIntegrationsPage />} />
        <Route path="mcp-zgoda" element={<McpConsentPage />} />
        <Route path="profil" element={<ProfilePage />} />
      </Route>
      <Route element={<PublicShell />}>
        <Route path="logowanie" element={<LoginPage />} />
        <Route path="logowanie/sukces" element={<ExternalLoginSuccessPage />} />
        <Route path="rejestracja" element={<RegisterPage />} />
        <Route path="potwierdz-email" element={<ConfirmEmailPage />} />
        <Route path="zapomnialem-hasla" element={<ForgotPasswordPage />} />
        <Route path="reset-hasla" element={<ResetPasswordPage />} />
        <Route path="*" element={<NotFoundPage />} />
      </Route>
    </Routes>
  );
}
