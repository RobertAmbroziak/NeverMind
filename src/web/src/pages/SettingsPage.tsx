import { useState } from "react";
import { authApi } from "../auth/authApi";
import { useAuth } from "../auth/AuthContext";
import { InstallButton } from "../components/InstallApp";
import { LangSwitch } from "../components/layout/LangSwitch";
import { PageHeader } from "../components/layout/PageHeader";
import { LegalLinks } from "../components/layout/Shells";
import { usePush } from "../components/PushBanner";
import { Alert } from "../components/ui/Alert";
import { Button } from "../components/ui/Button";
import { Chips, Row, Switch } from "../components/ui/controls";
import { getLang, tr } from "../i18n";
import { errorMessage } from "../lib/errors";
import { applyTheme, getTheme, themes } from "../lib/theme";
import { disablePush, enablePush, testPush } from "../push";

export function SettingsPage() {
  const { user, setUser } = useAuth();
  const push = usePush();
  const [theme, setTheme] = useState(getTheme);
  const [zoneError, setZoneError] = useState<string | null>(null);
  const deviceZone = Intl.DateTimeFormat().resolvedOptions().timeZone;
  const pushMeta = {
    on: tr("Włączone na tym urządzeniu", "On for this device"),
    off: tr("Wyłączone na tym urządzeniu", "Off for this device"),
    blocked: tr("Zablokowane w ustawieniach przeglądarki", "Blocked in the browser settings"),
    unsupported: tr("Na iPhonie najpierw dodaj aplikację do ekranu początkowego", "On an iPhone first add the app to the home screen"),
  };

  async function changeZone() {
    setZoneError(null);
    try {
      setUser(await authApi.setLocale(deviceZone, getLang()));
    } catch (err) {
      setZoneError(errorMessage(err));
    }
  }

  return (
    <div className="page">
      <PageHeader title={tr("Ustawienia", "Settings")} />
      <div className="list">
        <Row icon="bell" title={tr("Powiadomienia push", "Push notifications")} meta={push.state && pushMeta[push.state]} end={
          <Switch
            label={tr("Powiadomienia push", "Push notifications")}
            checked={push.state === "on"}
            disabled={push.busy || push.state === null || push.state === "unsupported" || push.state === "blocked"}
            onChange={(on) => void push.run(on ? enablePush : disablePush)}
          />
        } />
        {push.state === "on" && (
          <Button variant="ghost" loading={push.busy} onClick={() => void push.run(testPush)}>{tr("Wyślij powiadomienie próbne", "Send a test notification")}</Button>
        )}
        {push.error && <Alert tone="error">{push.error}</Alert>}
        <Row icon="repeat" title={tr("Domyślne przypomnienia", "Default reminders")} meta={tr("Godzina i liczba powiadomień", "Time and number of notifications")} to="/przypomnienia/domyslne" />
        <Row icon="clock" title={tr("Strefa czasowa", "Time zone")} meta={user?.timeZoneId ?? deviceZone} end={
          user?.timeZoneId && user.timeZoneId !== deviceZone
            ? <Button variant="ghost" onClick={() => void changeZone()}>{tr("Zmień na", "Change to")} {deviceZone}</Button>
            : undefined
        } />
        {zoneError && <Alert tone="error">{zoneError}</Alert>}
        <Row icon="globe" title={tr("Język", "Language")} end={<LangSwitch />} />
        <Row icon="spark" title={tr("Asystenci AI", "AI assistants")} meta={tr("Twórz zadania z ChatGPT lub Claude", "Create tasks from ChatGPT or Claude")} to="/integracje-ai" />
        <Row icon="user" title={tr("Konto", "Account")} meta={user?.isGuest ? tr("Gość", "Guest") : user?.email} to="/profil" />
      </div>

      <h2 className="section-title">{tr("Wygląd", "Appearance")}</h2>
      <Chips label={tr("Wygląd", "Appearance")} options={themes()} selected={theme} onSelect={(id) => { applyTheme(id); setTheme(id); }} />

      <InstallButton />
      <LegalLinks />
    </div>
  );
}
