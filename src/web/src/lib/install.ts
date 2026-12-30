import { useEffect, useState, useSyncExternalStore } from "react";

/** Installing the application: from the browser (PWA) or as an Android package (APK). */

interface BeforeInstallPromptEvent extends Event {
  prompt: () => Promise<unknown>;
}

let prompt: BeforeInstallPromptEvent | null = null;
const listeners = new Set<() => void>();

function setPrompt(value: BeforeInstallPromptEvent | null) {
  prompt = value;
  listeners.forEach((notify) => notify());
}

const APK_KEY = "nm.apk";

/** Call before the first render: the browser offers the installation only once, often before any page is ready. */
export function watchInstall() {
  window.addEventListener("beforeinstallprompt", (e) => {
    e.preventDefault();
    setPrompt(e as BeforeInstallPromptEvent);
  });
  window.addEventListener("appinstalled", () => setPrompt(null));

  // The Android package opens "/?apk=<its version>". Remembered for this window only: the browser shares localStorage with it.
  const url = new URL(window.location.href);
  const version = Number(url.searchParams.get("apk"));
  if (Number.isInteger(version) && version > 0) {
    try {
      window.sessionStorage.setItem(APK_KEY, String(version));
    } catch {
      // storage unavailable: no update notice
    }
    url.searchParams.delete("apk");
    window.history.replaceState(null, "", url.pathname + url.search + url.hash);
  }
}

function apkVersion(): number | null {
  try {
    return Number(window.sessionStorage.getItem(APK_KEY)) || null;
  } catch {
    return null;
  }
}

export const isAppleMobile = () =>
  /iPad|iPhone|iPod/.test(navigator.userAgent) || (navigator.platform === "MacIntel" && navigator.maxTouchPoints > 1);

export const isInstalled = () =>
  window.matchMedia("(display-mode: standalone)").matches || (navigator as { standalone?: boolean }).standalone === true;

/** The browser's own installation window, or null when it has to be done from the browser menu. */
export function useInstallPrompt(): (() => Promise<void>) | null {
  const current = useSyncExternalStore((notify) => {
    listeners.add(notify);
    return () => listeners.delete(notify);
  }, () => prompt);
  if (!current) return null;
  return async () => {
    setPrompt(null); // it can be used only once
    await current.prompt();
  };
}

export interface AndroidRelease {
  versionCode: number;
  versionName: string;
  url: string;
  size: number;
}

let release: Promise<AndroidRelease | null> | null = null;

/** The published package, or null when there is none (e.g. in development). */
async function loadRelease(): Promise<AndroidRelease | null> {
  try {
    const response = await fetch("/downloads/android.json", { cache: "no-cache" });
    if (!response.ok) return null;
    const data = (await response.json()) as AndroidRelease;
    return Number.isInteger(data.versionCode) && data.url.startsWith("/downloads/") ? data : null;
  } catch {
    return null;
  }
}

/** `update` is true when the user runs an older Android package. */
export function useAndroidRelease(): { release: AndroidRelease | null; insideApk: boolean; update: boolean } {
  const [value, setValue] = useState<AndroidRelease | null>(null);
  useEffect(() => {
    let active = true;
    void (release ??= loadRelease()).then((r) => {
      if (!r) release = null; // e.g. the server was just restarting: the next page asks again
      if (active) setValue(r);
    });
    return () => {
      active = false;
    };
  }, []);
  const running = apkVersion();
  return { release: value, insideApk: running !== null, update: value !== null && running !== null && running < value.versionCode };
}
