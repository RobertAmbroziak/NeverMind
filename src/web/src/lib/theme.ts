import { tr } from "../i18n";

export type Theme = "olive" | "amber" | "blue";

const STORAGE_KEY = "nm.theme";

export function themes(): { id: Theme; label: string }[] {
  return [
    { id: "olive", label: tr("Grafitowo-oliwkowy", "Graphite and olive") },
    { id: "amber", label: tr("Grafitowo-bursztynowy", "Graphite and amber") },
    { id: "blue", label: tr("Grafitowo-niebieski", "Graphite and blue") },
  ];
}

export function getTheme(): Theme {
  try {
    const stored = window.localStorage.getItem(STORAGE_KEY);
    if (stored === "amber" || stored === "blue") return stored;
  } catch {
    // storage unavailable
  }
  return "olive";
}

export function applyTheme(theme: Theme) {
  document.documentElement.dataset.theme = theme;
  try {
    window.localStorage.setItem(STORAGE_KEY, theme);
  } catch {
    // storage unavailable: the choice lasts for this visit
  }
}
