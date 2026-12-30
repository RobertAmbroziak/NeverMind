import { request } from "./lib/api";
import { tr } from "./i18n";

export type PushState = "unsupported" | "blocked" | "off" | "on";

const supported = () => "serviceWorker" in navigator && "PushManager" in window && "Notification" in window;

async function currentSubscription(): Promise<PushSubscription | null> {
  if (!supported()) return null;
  const registration = await navigator.serviceWorker.getRegistration();
  return (await registration?.pushManager.getSubscription()) ?? null;
}

function register(subscription: PushSubscription): Promise<void> {
  const { endpoint, keys } = subscription.toJSON();
  return request<void>("/api/push/devices", { method: "POST", auth: true, body: { endpoint, p256dh: keys?.p256dh, auth: keys?.auth } });
}

export async function getPushState(): Promise<PushState> {
  if (!supported()) return "unsupported";
  if (Notification.permission === "denied") return "blocked";
  return (await currentSubscription()) ? "on" : "off";
}

/** Must be called from a click: browsers show the permission question only then. */
export async function enablePush(): Promise<void> {
  if (!supported()) {
    throw new Error(tr(
      "Ta przeglądarka nie obsługuje powiadomień. Na iPhonie najpierw dodaj aplikację do ekranu początkowego.",
      "This browser does not support notifications. On an iPhone first add the app to the home screen.",
    ));
  }
  if ((await Notification.requestPermission()) !== "granted") {
    throw new Error(tr("Przeglądarka nie zezwoliła na powiadomienia. Zmień to w ustawieniach strony.", "The browser did not allow notifications. Change it in the site settings."));
  }
  const registration = await navigator.serviceWorker.ready;
  const { publicKey } = await request<{ publicKey: string }>("/api/push/key", { auth: true });
  const existing = await registration.pushManager.getSubscription();
  const options = { userVisibleOnly: true, applicationServerKey: publicKey };
  let subscription: PushSubscription;
  try {
    subscription = await registration.pushManager.subscribe(options);
  } catch (err) {
    // The old subscription belongs to different server keys (e.g. a new database).
    if (!existing) throw err;
    await existing.unsubscribe();
    subscription = await registration.pushManager.subscribe(options);
  }
  await register(subscription);
}

export async function disablePush(): Promise<void> {
  const subscription = await currentSubscription();
  if (!subscription) return;
  await request<void>("/api/push/devices/remove", { method: "POST", auth: true, body: { endpoint: subscription.endpoint } }).catch(() => {});
  await subscription.unsubscribe();
}

/** Ties the existing subscription of this browser to the account that has just signed in. */
export async function syncPush(): Promise<void> {
  const subscription = await currentSubscription();
  if (subscription) await register(subscription);
}

export const testPush = () => request<void>("/api/push/test", { method: "POST", auth: true });
