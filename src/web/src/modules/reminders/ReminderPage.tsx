import { useState } from "react";
import { Link, useNavigate, useParams } from "react-router-dom";
import { PageHeader } from "../../components/layout/PageHeader";
import { Alert } from "../../components/ui/Alert";
import { Button } from "../../components/ui/Button";
import { Card } from "../../components/ui/Card";
import { LoadState } from "../../components/ui/controls";
import { Icon } from "../../components/ui/Icon";
import { locale, tr } from "../../i18n";
import { money, relativeDate, shortTime, toIsoDate } from "../../lib/dates";
import { errorMessage } from "../../lib/errors";
import { useLoad } from "../../lib/useLoad";
import { remindersApi } from "./api";
import { alertText, kindIcon, repeatText } from "./format";

/** Opened also by tapping a notification, so the due dates with "Done" come first. */
export function ReminderPage() {
  const { id = "" } = useParams();
  const navigate = useNavigate();
  const { data, error, reload } = useLoad(() => remindersApi.get(id), [id]);
  const [busy, setBusy] = useState(false);
  const [actionError, setActionError] = useState<string | null>(null);

  async function run(action: () => Promise<void>) {
    setBusy(true);
    setActionError(null);
    try {
      await action();
      reload();
    } catch (err) {
      setActionError(errorMessage(err));
    } finally {
      setBusy(false);
    }
  }

  async function remove() {
    if (!window.confirm(tr("Usunąć to przypomnienie razem z historią?", "Delete this reminder with its history?"))) return;
    try {
      await remindersApi.remove(id);
      navigate("/przypomnienia", { replace: true });
    } catch (err) {
      setActionError(errorMessage(err));
    }
  }

  const header = (
    <PageHeader
      title={tr("Przypomnienie", "Reminder")}
      back="/przypomnienia"
      end={<Link to={`/przypomnienia/${id}/edycja`} className="icon-btn" aria-label={tr("Edytuj", "Edit")}><Icon name="note" /></Link>}
    />
  );
  if (!data) return <div className="page">{header}<LoadState error={error} reload={reload} /></div>;

  const { reminder: r, open, history } = data;
  const today = toIsoDate(new Date());
  return (
    <div className="page">
      {header}
      <div className="headline">
        <span className="row__icon"><Icon name={kindIcon(r)} /></span>
        <div>
          <h2>{r.title}</h2>
          <p className="muted">{repeatText(r)}, {shortTime(r.time)}{r.amount !== null && ` · ${money(r.amount)}`}</p>
        </div>
      </div>
      {r.note && <p className="note">{r.note}</p>}
      {actionError && <Alert tone="error">{actionError}</Alert>}

      {open.map((o) => (
        <Card key={o.date} eyebrow={o.date < today ? tr("Zaległe", "Overdue") : tr("Najbliższy termin", "Next date")} title={relativeDate(o.date)}>
          {o.snoozedUntilUtc && (
            <p className="snoozed" role="status"><Icon name="bell" size={18} /> {tr("Odłożone. Przypomnę", "Snoozed. Next reminder:")} {new Date(o.snoozedUntilUtc).toLocaleString(locale(), { dateStyle: "medium", timeStyle: "short" })}</p>
          )}
          <div className="two">
            {o.snoozedUntilUtc
              ? <Button variant="secondary" disabled={busy} onClick={() => void run(() => remindersApi.cancelSnooze(id, o.date))}>{tr("Anuluj odłożenie", "Cancel snooze")}</Button>
              : o.date <= today
              ? <Button variant="secondary" disabled={busy || !r.pushEnabled} onClick={() => void run(() => remindersApi.snooze(id, o.date, 60))}>{tr("Odłóż o godzinę", "Snooze an hour")}</Button>
              : <span />}
            <Button disabled={busy} icon={<Icon name="check" size={18} />} onClick={() => void run(() => remindersApi.setDone(id, o.date, true))}>{tr("Wykonane", "Done")}</Button>
          </div>
        </Card>
      ))}
      {open.length === 0 && <Alert tone="success">{tr("Wszystkie terminy są wykonane.", "All dates are done.")}</Alert>}

      <Card title={tr("Powiadomienia", "Notifications")}>
        <p className="muted">
          {!r.pushEnabled || r.alerts.length === 0 ? tr("Bez powiadomienia", "No notification") : r.alerts.map(alertText).join(", ")}
        </p>
      </Card>

      {history.length > 0 && (
        <Card title={tr("Historia", "History")}>
          <ul className="history">
            {history.map((o) => (
              <li key={o.date}>
                <span><Icon name="check" size={16} /> {relativeDate(o.date)}</span>
                <button type="button" className="link-btn" disabled={busy} onClick={() => void run(() => remindersApi.setDone(id, o.date, false))}>{tr("Cofnij", "Undo")}</button>
              </li>
            ))}
          </ul>
        </Card>
      )}
      <Button variant="danger" block icon={<Icon name="trash" size={18} />} onClick={() => void remove()}>{tr("Usuń przypomnienie", "Delete reminder")}</Button>
    </div>
  );
}
