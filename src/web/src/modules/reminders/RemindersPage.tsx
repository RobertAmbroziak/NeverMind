import { useState } from "react";
import { useSearchParams } from "react-router-dom";
import { PageHeader } from "../../components/layout/PageHeader";
import { Chips, Empty, Fab, FinishedToggle, LoadState, Pager, Row } from "../../components/ui/controls";
import { tr } from "../../i18n";
import { money, relativeDate } from "../../lib/dates";
import { useLoad } from "../../lib/useLoad";
import { remindersApi, type ReminderDto } from "./api";
import { kindIcon, repeatText } from "./format";

const PAGE_SIZE = 10;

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
  const [showFinished, setShowFinished] = useState(false);
  const matching = data?.filter(FILTERS[filter]);
  // Without a next date there is nothing left to do.
  const finished = matching?.filter((r) => !r.next).length ?? 0;
  const shown = showFinished ? matching : matching?.filter((r) => r.next);
  // In the address, so that the back button returns to the same page of the list.
  const [params, setParams] = useSearchParams();
  const pages = Math.max(1, Math.ceil((shown?.length ?? 0) / PAGE_SIZE));
  const page = Math.min(pages, Math.max(1, Math.floor(Number(params.get("strona"))) || 1));

  function goTo(next: number) {
    setParams(next > 1 ? { strona: String(next) } : {}, { replace: true });
    window.scrollTo({ top: 0 });
  }

  function meta(r: ReminderDto): string {
    const parts = [r.repeat === "none" ? null : repeatText(r)];
    if (!r.next) parts.push(tr("zakończone", "finished"));
    else parts.push(r.isOverdue ? `${tr("zaległe", "overdue")}: ${relativeDate(r.next)}` : relativeDate(r.next));
    if (r.amount !== null) parts.push(money(r.amount));
    if (r.next && (!r.pushEnabled || r.alerts.length === 0)) parts.push(tr("bez powiadomienia", "no notification"));
    return parts.filter(Boolean).join(" · ");
  }

  return (
    <div className="page">
      <PageHeader title={tr("Przypomnienia", "Reminders")} back="/" />
      <Chips
        label={tr("Filtr", "Filter")}
        selected={filter}
        onSelect={(next) => { setFilter(next); goTo(1); }}
        options={[
          { id: "all", label: tr("Wszystkie", "All") },
          { id: "repeating", label: tr("Cykliczne", "Repeating") },
          { id: "once", label: tr("Jednorazowe", "One-time") },
          { id: "payment", label: tr("Płatności", "Payments") },
          { id: "anniversary", label: tr("Rocznice", "Anniversaries") },
        ]}
      />
      {!shown ? <LoadState error={error} reload={reload} /> : shown.length === 0 ? (
        <Empty icon="bell">{finished > 0 ? tr("Wszystko załatwione.", "Everything is done.") : tr("Nic tu jeszcze nie ma. Dodaj pierwsze przypomnienie przyciskiem +.", "Nothing here yet. Add the first reminder with the + button.")}</Empty>
      ) : (
        <div className="list">
          {shown.slice((page - 1) * PAGE_SIZE, page * PAGE_SIZE).map((r) => (
            <Row
              key={r.id}
              icon={r.next ? kindIcon(r) : "check"}
              title={r.title}
              meta={meta(r)}
              tone={r.isOverdue ? "overdue" : r.next ? undefined : "finished"}
              to={`/przypomnienia/${r.id}`}
            />
          ))}
        </div>
      )}
      <Pager page={page} pages={pages} onChange={goTo} />
      <FinishedToggle count={finished} shown={showFinished} onChange={(show) => { setShowFinished(show); goTo(1); }} />
      <Fab to="/przypomnienia/nowe" label={tr("Nowe przypomnienie", "New reminder")} />
    </div>
  );
}
