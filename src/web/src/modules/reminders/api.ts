import { request } from "../../lib/api";

export type ReminderKind = "general" | "payment" | "anniversary";
export type RepeatUnit = "none" | "day" | "week" | "month" | "year";

export interface ReminderInput {
  title: string;
  note: string | null;
  kind: ReminderKind;
  amount: number | null;
  startDate: string;
  time: string;
  repeat: RepeatUnit;
  interval: number;
  endDate: string | null;
  /** Minutes before the due time; negative = after it. */
  alerts: number[];
  pushEnabled: boolean;
}

export interface ReminderDto extends ReminderInput {
  id: string;
  /** The oldest overdue date, otherwise the next one; null = nothing left. */
  next: string | null;
  isOverdue: boolean;
}

export interface OccurrenceDto {
  date: string;
  doneAtUtc: string | null;
  snoozedUntilUtc: string | null;
}

export interface ReminderDetails {
  reminder: ReminderDto;
  open: OccurrenceDto[];
  history: OccurrenceDto[];
}

export interface ReminderSettings {
  defaultTime: string;
  defaultAlerts: number[];
}

const base = "/api/reminders";

export const remindersApi = {
  list: () => request<ReminderDto[]>(base, { auth: true }),
  get: (id: string) => request<ReminderDetails>(`${base}/${id}`, { auth: true }),
  create: (body: ReminderInput) => request<ReminderDto>(base, { method: "POST", auth: true, body }),
  update: (id: string, body: ReminderInput) => request<ReminderDto>(`${base}/${id}`, { method: "PUT", auth: true, body }),
  remove: (id: string) => request<void>(`${base}/${id}`, { method: "DELETE", auth: true }),
  setPush: (id: string, enabled: boolean) => request<void>(`${base}/${id}/push`, { method: "PUT", auth: true, body: { enabled } }),
  setDone: (id: string, date: string, done: boolean) =>
    request<void>(`${base}/${id}/occurrences/${date}/done`, { method: done ? "PUT" : "DELETE", auth: true }),
  cancelSnooze: (id: string, date: string) =>
    request<void>(`${base}/${id}/occurrences/${date}/snooze`, { method: "DELETE", auth: true }),
  snooze: (id: string, date: string, minutes: number) =>
    request<void>(`${base}/${id}/occurrences/${date}/snooze`, { method: "POST", auth: true, body: { minutes } }),
  settings: () => request<ReminderSettings>(`${base}/settings`, { auth: true }),
  saveSettings: (body: ReminderSettings) => request<void>(`${base}/settings`, { method: "PUT", auth: true, body }),
};
