import { cleanupOutdatedCaches, createHandlerBoundToURL, precacheAndRoute } from "workbox-precaching";
import { NavigationRoute, registerRoute } from "workbox-routing";
import { API_BASE } from "./lib/config";

declare const self: ServiceWorkerGlobalScope & { __WB_MANIFEST: Array<{ url: string; revision: string | null }> };

/** Mirrors PushMessage in Api/Push/PushService.cs. */
interface PushMessage {
  title: string;
  body: string;
  url: string;
  tag: string;
  token: string | null;
  lang: "pl" | "en";
}

cleanupOutdatedCaches();
precacheAndRoute(self.__WB_MANIFEST);
if (import.meta.env.PROD) {
  registerRoute(new NavigationRoute(createHandlerBoundToURL("/index.html"), {
    // API calls, OAuth redirects and static files (legal pages, assetlinks.json) are not routes of the app.
    denylist: [/^\/api\//, /^\/signin-/, /^\/oauth\//, /^\/mcp(\/|$)/, /^\/downloads\//, /^\/\.well-known\//, /\.html$/],
  }));
}

self.addEventListener("install", () => void self.skipWaiting());
self.addEventListener("activate", (event) => event.waitUntil(self.clients.claim()));

function show(message: PushMessage): Promise<void> {
  const pl = message.lang !== "en";
  // "actions" is missing from the TypeScript definitions; iPhones ignore it and only open the app.
  const options: NotificationOptions & { actions?: { action: string; title: string }[]; renotify?: boolean; vibrate?: number[] } = {
    body: message.body,
    icon: "/icons/icon-192.png",
    badge: "/icons/badge.png",
    // The same reminder and date replaces its previous notification; different ones stay side by side.
    tag: message.tag,
    renotify: true,
    vibrate: [250, 120, 250],
    data: message,
    actions: message.token
      ? [
          { action: "snooze", title: pl ? "Odłóż o godzinę" : "Snooze an hour" },
          { action: "done", title: pl ? "Wykonane" : "Done" },
        ]
      : [],
  };
  return self.registration.showNotification(message.title, options);
}

self.addEventListener("push", (event) => {
  if (event.data) event.waitUntil(show(event.data.json() as PushMessage));
});

self.addEventListener("notificationclick", (event) => {
  const message = event.notification.data as PushMessage;
  event.notification.close();
  event.waitUntil(event.action ? act(message, event.action) : open(message.url));
});

async function act(message: PushMessage, action: string): Promise<void> {
  try {
    const response = await fetch(`${API_BASE}/api/reminders/push-action`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ token: message.token, action }),
    });
    if (!response.ok) throw new Error(String(response.status));
    const { snoozedUntilUtc } = (await response.json()) as { snoozedUntilUtc: string | null };
    for (const client of await self.clients.matchAll({ type: "window", includeUncontrolled: true })) client.postMessage("changed");
    if (action === "snooze" && snoozedUntilUtc) await confirmSnooze(message, snoozedUntilUtc);
  } catch {
    // Never lose a tap silently: bring the notification back with an explanation.
    await show({
      ...message,
      body: message.lang === "en" ? "Could not save. Check your connection and try again." : "Nie udało się zapisać. Sprawdź internet i spróbuj ponownie.",
    });
  }
}

/** A tap on "Snooze" would otherwise only make the notification disappear. Closes by itself after a few seconds. */
async function confirmSnooze(message: PushMessage, until: string): Promise<void> {
  const en = message.lang === "en";
  const time = new Date(until).toLocaleTimeString(en ? "en-GB" : "pl-PL", { hour: "2-digit", minute: "2-digit" });
  await self.registration.showNotification(message.title, {
    body: `${en ? "Snoozed until" : "Odłożone do"} ${time}`,
    icon: "/icons/icon-192.png",
    badge: "/icons/badge.png",
    tag: message.tag,
    silent: true,
    data: { ...message, token: null },
  });
  await new Promise((resolve) => setTimeout(resolve, 5000));
  for (const n of await self.registration.getNotifications({ tag: message.tag })) {
    if ((n.data as PushMessage).token === null) n.close();
  }
}

async function open(url: string): Promise<void> {
  const [client] = await self.clients.matchAll({ type: "window", includeUncontrolled: true });
  if (!client) {
    await self.clients.openWindow(url);
    return;
  }
  await client.focus();
  // navigate() is refused for a window this worker does not control yet.
  await client.navigate(url).catch(() => self.clients.openWindow(url));
}
