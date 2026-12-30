import { locale, tr } from "../i18n";

/** Dates from the API are plain "YYYY-MM-DD" strings, times "HH:mm:ss". */
export function parseDate(value: string): Date {
  const [y, m, d] = value.split("-").map(Number);
  return new Date(y, m - 1, d);
}

export function toIsoDate(date: Date): string {
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, "0")}-${String(date.getDate()).padStart(2, "0")}`;
}

export const shortTime = (time: string) => time.slice(0, 5);

export function daysBetween(from: string, to: string): number {
  return Math.round((parseDate(to).getTime() - parseDate(from).getTime()) / 86_400_000);
}

/** "Dziś", "Jutro", "wt., 12 maja" or with the year when it is not the current one. */
export function relativeDate(date: string, today: string = toIsoDate(new Date())): string {
  const days = daysBetween(today, date);
  if (days === 0) return tr("Dziś", "Today");
  if (days === 1) return tr("Jutro", "Tomorrow");
  if (days === -1) return tr("Wczoraj", "Yesterday");
  const sameYear = date.slice(0, 4) === today.slice(0, 4);
  return parseDate(date).toLocaleDateString(locale(), {
    weekday: Math.abs(days) < 7 ? "short" : undefined,
    day: "numeric",
    month: "long",
    year: sameYear ? undefined : "numeric",
  });
}

/** Polish plural forms: 1 zadanie, 2 zadania, 5 zadań. */
export function plural(n: number, one: string, few: string, many: string): string {
  if (n === 1) return one;
  const d = n % 10;
  const h = n % 100;
  return d >= 2 && d <= 4 && (h < 12 || h > 14) ? few : many;
}

export function money(amount: number): string {
  return amount.toLocaleString(locale(), { style: "currency", currency: "PLN" });
}
