import { useRef } from "react";
import { tr } from "../i18n";
import { isAppleMobile, isInstalled, useAndroidRelease, useInstallPrompt } from "../lib/install";
import { Button } from "./ui/Button";
import { Icon } from "./ui/Icon";

/** Puts the icon on the home screen. Browsers without their own window (iPhone, Firefox) get instructions. */
export function InstallButton({ variant = "secondary" }: { variant?: "secondary" | "ghost" }) {
  const install = useInstallPrompt();
  const dialog = useRef<HTMLDialogElement>(null);
  if (isInstalled()) return null;

  function start() {
    if (install) install().catch(() => dialog.current?.showModal());
    else dialog.current?.showModal();
  }

  return (
    <>
      <Button variant={variant} block icon={<Icon name="download" />} onClick={start}>{tr("Zainstaluj na tym urządzeniu", "Install on this device")}</Button>
      <dialog ref={dialog} className="dialog" aria-label={tr("Instalacja aplikacji", "Installing the app")}>
        <h2>{tr("Dodaj NeverMind do ekranu głównego", "Add NeverMind to the home screen")}</h2>
        {isAppleMobile() ? (
          <ol>
            <li>{tr("Otwórz tę stronę w Safari.", "Open this page in Safari.")}</li>
            <li>{tr("Dotknij przycisku Udostępnij (kwadrat ze strzałką).", "Tap the Share button (a square with an arrow).")}</li>
            <li>{tr("Wybierz „Do ekranu początkowego” i potwierdź „Dodaj”.", "Choose “Add to Home Screen” and confirm with “Add”.")}</li>
            <li>{tr("Uruchom NeverMind z nowej ikony i włącz powiadomienia.", "Start NeverMind from the new icon and turn on notifications.")}</li>
          </ol>
        ) : (
          <ol>
            <li>{tr("Otwórz menu przeglądarki (⋮).", "Open the browser menu (⋮).")}</li>
            <li>{tr("Wybierz „Zainstaluj aplikację” albo „Dodaj do ekranu głównego”.", "Choose “Install app” or “Add to home screen”.")}</li>
            <li>{tr("Jeśli nie ma tej opcji, otwórz stronę w Chrome lub Edge.", "If the option is missing, open the page in Chrome or Edge.")}</li>
          </ol>
        )}
        <form method="dialog"><Button type="submit" block>{tr("Rozumiem", "Got it")}</Button></form>
      </dialog>
    </>
  );
}

/** Link in the footer. Hidden on an iPhone and when nothing has been published. */
export function ApkLink() {
  const { release, insideApk, update } = useAndroidRelease();
  if (!release || isAppleMobile()) return null;
  return (
    <a className="apk-link" href={release.url} download>
      <Icon name="download" size={18} />
      {tr("Aplikacja na Androida (APK)", "Android app (APK)")} {release.versionName} · {insideApk && !update ? tr("masz najnowszą", "up to date") : `${(release.size / 1_048_576).toFixed(1)} MB`}
    </a>
  );
}

/** Packages from outside Google Play do not update themselves, so the home screen tells about a new one. */
export function ApkUpdateBanner() {
  const { release, update } = useAndroidRelease();
  if (!release || !update) return null;
  return (
    <div className="banner">
      <Icon name="download" />
      <p>{tr("Jest nowa wersja aplikacji", "A new version of the app is available")}: {release.versionName}</p>
      <a className="btn btn--primary btn--small" href={release.url} download><span>{tr("Pobierz", "Download")}</span></a>
    </div>
  );
}
