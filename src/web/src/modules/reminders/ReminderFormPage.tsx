import { useState, type FormEvent } from "react";
import { useNavigate, useParams } from "react-router-dom";
import { PageHeader } from "../../components/layout/PageHeader";
import { Alert } from "../../components/ui/Alert";
import { Button } from "../../components/ui/Button";
import { Chips, LoadState } from "../../components/ui/controls";
import { Field } from "../../components/ui/Field";
import { TimeField } from "../../components/ui/TimeField";
import { tr } from "../../i18n";
import { shortTime, toIsoDate } from "../../lib/dates";
import { errorMessage } from "../../lib/errors";
import { useLoad } from "../../lib/useLoad";
import { AlertPicker } from "./AlertPicker";
import { remindersApi, type ReminderInput, type ReminderKind, type RepeatUnit } from "./api";
import { unitName } from "./format";

/** Also the title of a reminder saved without one. */
const kindName = (kind: ReminderKind) => ({
  general: tr("Przypomnienie", "Reminder"),
  payment: tr("Płatność", "Payment"),
  anniversary: tr("Rocznica / urodziny", "Anniversary / birthday"),
})[kind];

const USUAL_REPEAT: Record<ReminderKind, RepeatUnit> = { general: "none", payment: "month", anniversary: "year" };

export function ReminderFormPage() {
  const { id } = useParams();
  const { data, error, reload } = useLoad<ReminderInput>(async () => {
    if (id) return (await remindersApi.get(id)).reminder;
    const defaults = await remindersApi.settings();
    return {
      title: "", note: null, kind: "general", amount: null, startDate: toIsoDate(new Date()), time: defaults.defaultTime,
      repeat: "none", interval: 1, endDate: null, alerts: defaults.defaultAlerts, pushEnabled: defaults.defaultAlerts.length > 0,
    };
  }, [id]);

  return (
    <div className="page">
      <PageHeader title={id ? tr("Edycja przypomnienia", "Edit reminder") : tr("Nowe przypomnienie", "New reminder")} back={id ? `/przypomnienia/${id}` : "/przypomnienia"} />
      {data ? <ReminderForm id={id} initial={data} /> : <LoadState error={error} reload={reload} />}
    </div>
  );
}

function ReminderForm({ id, initial }: { id?: string; initial: ReminderInput }) {
  const navigate = useNavigate();
  const [form, setForm] = useState<ReminderInput>({ ...initial, time: shortTime(initial.time) });
  const [amount, setAmount] = useState(initial.amount?.toString().replace(".", ",") ?? "");
  const [interval, setInterval] = useState(String(initial.interval));
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const set = (change: Partial<ReminderInput>) => setForm((f) => ({ ...f, ...change }));

  function setKind(kind: ReminderKind) {
    // Follow the usual cycle of the new kind unless the user has already picked another one.
    set(form.repeat === USUAL_REPEAT[form.kind] ? { kind, repeat: USUAL_REPEAT[kind] } : { kind });
  }

  async function onSubmit(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    const value = amount.trim() === "" ? null : Number(amount.replace(/\s/g, "").replace(",", "."));
    if (form.kind === "payment" && value !== null && !Number.isFinite(value)) {
      setError(tr("Podaj poprawną kwotę, np. 129,99.", "Enter a valid amount, e.g. 129.99."));
      return;
    }
    setBusy(true);
    setError(null);
    try {
      const body: ReminderInput = { ...form, title: form.title.trim() || kindName(form.kind), time: `${form.time}:00`, amount: form.kind === "payment" ? value : null, interval: Number(interval) || 0 };
      const saved = id ? await remindersApi.update(id, body) : await remindersApi.create(body);
      navigate(id ? `/przypomnienia/${saved.id}` : "/przypomnienia", { replace: true });
    } catch (err) {
      setError(errorMessage(err));
      setBusy(false);
    }
  }

  return (
    <form className="stack-lg" onSubmit={onSubmit}>
      <Field label={tr("Tytuł (opcjonalnie)", "Title (optional)")} value={form.title} maxLength={200} autoFocus={!id} placeholder={tr("np. Rachunek za internet", "e.g. Internet bill")} onChange={(e) => set({ title: e.target.value })} />

      <Chips
        label={tr("Rodzaj", "Kind")}
        selected={form.kind}
        onSelect={setKind}
        options={[
          { id: "general", label: tr("Ogólne", "General") },
          { id: "payment", label: kindName("payment") },
          { id: "anniversary", label: kindName("anniversary") },
        ]}
      />
      {form.kind === "payment" && <Field label={tr("Kwota (zł, opcjonalnie)", "Amount (PLN, optional)")} inputMode="decimal" value={amount} onChange={(e) => setAmount(e.target.value)} />}

      <div className="two">
        <Field
          label={form.repeat === "none" ? tr("Data", "Date") : tr("Pierwszy termin", "First date")}
          type="date" required value={form.startDate} onChange={(e) => set({ startDate: e.target.value })}
          hint={form.kind === "anniversary" ? tr("Może być data urodzenia.", "It can be the date of birth.") : undefined}
        />
        <TimeField label={tr("Godzina", "Time")} required value={form.time} onChange={(time) => set({ time })} />
      </div>

      <fieldset className="group">
        <legend>{tr("Powtarzanie", "Repeat")}</legend>
        <Chips
          label={tr("Powtarzanie", "Repeat")}
          selected={form.repeat}
          onSelect={(repeat) => set({ repeat })}
          options={[
            { id: "none", label: tr("Nie", "No") },
            { id: "day", label: tr("Dni", "Days") },
            { id: "week", label: tr("Tygodnie", "Weeks") },
            { id: "month", label: tr("Miesiące", "Months") },
            { id: "year", label: tr("Lata", "Years") },
          ]}
        />
        {form.repeat !== "none" && (
          <>
            <label className="inline">
              {tr("Co", "Every")}
              <input className="field__input field__input--short" type="number" min={1} max={99} inputMode="numeric" value={interval} onChange={(e) => setInterval(e.target.value)} />
              {unitName(form.repeat, Number(interval) || 1)}
            </label>
            <Field label={tr("Koniec (opcjonalnie)", "End (optional)")} type="date" min={form.startDate} value={form.endDate ?? ""} onChange={(e) => set({ endDate: e.target.value || null })} />
          </>
        )}
      </fieldset>

      {/* No time chosen = a silent reminder. Editing something else leaves one muted on the list as it is. */}
      <AlertPicker value={form.alerts} onChange={(alerts) => set({ alerts, pushEnabled: alerts.length > 0 })} />
      {form.alerts.length === 0
        ? <p className="muted">{tr("Bez powiadomień, tylko na liście.", "No notifications, only on the list.")}</p>
        : !form.pushEnabled && <p className="muted">{tr("Wyciszone suwakiem na liście przypomnień.", "Muted with the switch on the list of reminders.")}</p>}

      <label className="field">
        <span className="field__label">{tr("Notatka (opcjonalnie)", "Note (optional)")}</span>
        <textarea className="field__input" rows={3} maxLength={2000} value={form.note ?? ""} onChange={(e) => set({ note: e.target.value })} />
      </label>

      {error && <Alert tone="error">{error}</Alert>}
      <Button type="submit" block loading={busy}>{tr("Zapisz", "Save")}</Button>
    </form>
  );
}
