import { useState } from "react";
import { PageHeader } from "../../components/layout/PageHeader";
import { Alert } from "../../components/ui/Alert";
import { Chips, Empty, Fab, LoadState, Row, Switch } from "../../components/ui/controls";
import { tr } from "../../i18n";
import { money, relativeDate } from "../../lib/dates";
import { errorMessage } from "../../lib/errors";
import { useLoad } from "../../lib/useLoad";
import { remindersApi, type ReminderDto } from "./api";
import { kindIcon, repeatText } from "./format";

type Filter = "all" | "repeating" | "once" | "payment" | "anniversary";

const FILTERS: Record<Filter, (r: ReminderDto) => boolean> = {
  all: () => true,
  repeating: (r) => r.repeat !== "none",
  once: (r) => r.repeat === "none",
  payment: (r) => r.kind === "payment",
  anniversary: (r) => r.kind === "anniversary",
};

export function RemindersPage() {
  const { data, error, reload } = useLoad(remindersApi.list, []);
  const [filter, setFilter] = useState<Filter>("all");
  const [actionError, setActionError] = useState<string | null>(null);
  const shown = data?.filter(FILTERS[filter]);

  async function setPush(id: string, enabled: boolean) {
    setActionError(null);
    try {
      await remindersApi.setPush(id, enabled);
    } catch (err) {
      setActionError(errorMessage(err));
    }
    reload();
  }

  function meta(r: ReminderDto): string {
    const parts = [r.repeat === "none" ? null : repeatText(r)];
    if (!r.next) parts.push(tr("zakończone", "finished"));
    else parts.push(r.isOverdue ? `${tr("zaległe", "overdue")}: ${relativeDate(r.next)}` : relativeDate(r.next));
    if (r.amount !== null) parts.push(money(r.amount));
    return parts.filter(Boolean).join(" · ");
  }

  return (
    <div className="page">
      <PageHeader title={tr("Przypomnienia", "Reminders")} back="/" />
      <Chips
        label={tr("Filtr", "Filter")}
        selected={filter}
        onSelect={setFilter}
        options={[
          { id: "all", label: tr("Wszystkie", "All") },
          { id: "repeating", label: tr("Cykliczne", "Repeating") },
          { id: "once", label: tr("Jednorazowe", "One-time") },
          { id: "payment", label: tr("Płatności", "Payments") },
          { id: "anniversary", label: tr("Rocznice", "Anniversaries") },
        ]}
      />
      {actionError && <Alert tone="error">{actionError}</Alert>}
      {!shown ? <LoadState error={error} reload={reload} /> : shown.length === 0 ? (
        <Empty icon="bell">{tr("Nic tu jeszcze nie ma. Dodaj pierwsze przypomnienie przyciskiem +.", "Nothing here yet. Add the first reminder with the + button.")}</Empty>
      ) : (
        <div className="list">
          {shown.map((r) => (
            <Row
              key={r.id}
              icon={kindIcon(r)}
              title={r.title}
              meta={meta(r)}
              tone={r.isOverdue ? "overdue" : undefined}
              to={`/przypomnienia/${r.id}`}
              end={r.alerts.length > 0 && <Switch label={`${tr("Powiadomienia", "Notifications")}: ${r.title}`} checked={r.pushEnabled} onChange={(on) => void setPush(r.id, on)} />}
            />
          ))}
        </div>
      )}
      <Fab to="/przypomnienia/nowe" label={tr("Nowe przypomnienie", "New reminder")} />
    </div>
  );
}
