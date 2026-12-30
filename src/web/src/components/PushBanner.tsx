import { useEffect, useState } from "react";
import { tr } from "../i18n";
import { errorMessage } from "../lib/errors";
import { enablePush, getPushState, type PushState } from "../push";
import { ApiError } from "../lib/api";
import { Icon } from "./ui/Icon";

export function usePush() {
  const [state, setState] = useState<PushState | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    getPushState().then(setState).catch(() => setState("unsupported"));
  }, []);

  async function run(action: () => Promise<void>) {
    setBusy(true);
    setError(null);
    try {
      await action();
    } catch (err) {
      setError(err instanceof ApiError ? errorMessage(err) : err instanceof Error && err.name === "Error" ? err.message
        : tr("Przeglądarka nie włączyła powiadomień. Spróbuj ponownie.", "The browser did not turn notifications on. Please try again."));
    } finally {
      setState(await getPushState().catch(() => "unsupported" as const));
      setBusy(false);
    }
  }

  return { state, busy, error, run };
}

/** Reminders without notifications are of little use, so the home screen asks until they are on. */
export function PushBanner() {
  const { state, busy, error, run } = usePush();
  if (state !== "off") return null;
  return (
    <div className="banner">
      <Icon name="bell" />
      <p>{error ?? tr("Włącz powiadomienia, żeby przypomnienia przychodziły na to urządzenie.", "Turn on notifications to get reminders on this device.")}</p>
      <button type="button" className="btn btn--primary btn--small" disabled={busy} onClick={() => void run(enablePush)}><span>{tr("Włącz", "Turn on")}</span></button>
    </div>
  );
}
