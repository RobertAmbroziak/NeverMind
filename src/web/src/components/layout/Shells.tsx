import { Link, NavLink, Outlet } from "react-router-dom";
import { modules } from "../../modules";
import { getLang, tr } from "../../i18n";
import { Icon, type IconName } from "../ui/Icon";
import { ApkLink } from "../InstallApp";
import { RequireAuth } from "../auth/RequireAuth";
import { LangSwitch } from "./LangSwitch";

/** The signed-in application: content and the navigation bar (at the bottom on a phone, on the left on a computer). */
export function AppShell() {
  const items: { to: string; icon: IconName; label: string }[] = [
    { to: "/", icon: "home", label: tr("Start", "Home") },
    ...modules.filter((m) => m.inNavigation).map((m) => ({ to: m.path, icon: m.icon, label: m.label() })),
    { to: "/ustawienia", icon: "settings", label: tr("Ustawienia", "Settings") },
  ];
  return (
    <RequireAuth>
      <div className="app">
        <main className="app__main"><Outlet /></main>
        <nav className="nav" aria-label={tr("Główna nawigacja", "Main navigation")}>
          {items.map((i) => (
            <NavLink key={i.to} to={i.to} end={i.to === "/"} className="nav__item" title={i.label}>
              <Icon name={i.icon} />
              <span className="nav__label">{i.label}</span>
            </NavLink>
          ))}
        </nav>
      </div>
    </RequireAuth>
  );
}

/** Welcome, sign-in and other pages without an account. */
export function PublicShell() {
  return (
    <div className="public">
      <header className="public__top">
        <Link to="/" className="brand"><img src="/icons/icon-192.png" alt="" width="30" height="30" />NeverMind</Link>
        <LangSwitch />
      </header>
      <main className="public__main"><Outlet /></main>
      <LegalLinks />
    </div>
  );
}

/** The Android package and the legal pages: plain links, because they are outside the SPA. */
export function LegalLinks() {
  return (
    <footer className="legal">
      <ApkLink />
      <a href={`/privacy.html?lang=${getLang()}`}>{tr("Prywatność", "Privacy")}</a>
      <a href={`/data-deletion.html?lang=${getLang()}`}>{tr("Usuwanie danych", "Data deletion")}</a>
      <a href={`/terms.html?lang=${getLang()}`}>{tr("Regulamin", "Terms")}</a>
    </footer>
  );
}
