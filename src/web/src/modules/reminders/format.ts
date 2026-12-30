import type { IconName } from "../../components/ui/Icon";
import { getLang, locale, tr } from "../../i18n";
import { parseDate, plural } from "../../lib/dates";
import type { ReminderDto, ReminderKind, RepeatUnit } from "./api";

export function kindIcon(r: { kind: ReminderKind; repeat: RepeatUnit }): IconName {
  if (r.kind === "payment") return "wallet";
  if (r.kind === "anniversary") return "gift";
  return r.repeat === "none" ? "calendar" : "repeat";
}

/** Unit after a number: "co 3 miesiące", "every 3 months". */
export function unitName(unit: Exclude<RepeatUnit, "none">, n: number): string {
  if (getLang() === "en") return n === 1 ? unit : `${unit}s`;
  return {
    day: plural(n, "dzień", "dni", "dni"),
    week: plural(n, "tydzień", "tygodnie", "tygodni"),
    month: plural(n, "miesiąc", "miesiące", "miesięcy"),
    year: plural(n, "rok", "lata", "lat"),
  }[unit];
}

export function repeatText(r: Pick<ReminderDto, "repeat" | "interval" | "startDate">): string {
  if (r.repeat === "none") return tr("Jednorazowo", "Once");
  const every = r.interval === 1
    ? `${tr("Co", "Every")} ${unitName(r.repeat, 1)}`
    : `${tr("Co", "Every")} ${r.interval} ${unitName(r.repeat, r.interval)}`;
  const start = parseDate(r.startDate);
  const format = (options: Intl.DateTimeFormatOptions) => start.toLocaleDateString(locale(), options);
  switch (r.repeat) {
    case "week": return `${every}, ${format({ weekday: "long" })}`;
    case "month": return `${every}, ${tr(`${start.getDate()}. dzień`, `day ${start.getDate()}`)}`;
    case "year": return `${every}, ${format({ day: "numeric", month: "long" })}`;
    default: return every;
  }
}

export function alertText(minutes: number): string {
  if (minutes === 0) return tr("W terminie", "At the time");
  const n = Math.abs(minutes);
  const [value, unit] = n % 10080 === 0 ? [n / 10080, "week"] : n % 1440 === 0 ? [n / 1440, "day"] : n % 60 === 0 ? [n / 60, "hour"] : [n, "minute"];
  const name = getLang() === "en" ? (value === 1 ? unit : `${unit}s`) : {
    week: plural(value, "tydzień", "tygodnie", "tygodni"),
    day: plural(value, "dzień", "dni", "dni"),
    hour: plural(value, "godzinę", "godziny", "godzin"),
    minute: plural(value, "minutę", "minuty", "minut"),
  }[unit as "week" | "day" | "hour" | "minute"];
  return minutes > 0 ? `${value} ${name} ${tr("wcześniej", "before")}` : `${value} ${name} ${tr("po terminie", "after")}`;
}
