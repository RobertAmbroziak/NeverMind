import type { ReactNode } from "react";
import { Link } from "react-router-dom";
import { cx } from "../../lib/cx";
import { tr } from "../../i18n";
import { Icon, type IconName } from "./Icon";

export function Switch({ checked, onChange, label, disabled }: { checked: boolean; onChange: (checked: boolean) => void; label: string; disabled?: boolean }) {
  return (
    <button type="button" role="switch" aria-checked={checked} aria-label={label} disabled={disabled} className="switch" onClick={() => onChange(!checked)}>
      <span className="switch__thumb" />
    </button>
  );
}

export function CheckBox({ checked, onChange, label }: { checked: boolean; onChange: (checked: boolean) => void; label: string }) {
  return (
    <button type="button" role="checkbox" aria-checked={checked} aria-label={label} className="check" onClick={() => onChange(!checked)}>
      <span className="check__box">{checked && <Icon name="check" size={16} />}</span>
    </button>
  );
}

/** × takes a finished thing off the list, the arrow brings it back. */
export function FinishButton({ done, onChange, title }: { done: boolean; onChange: (done: boolean) => void; title: string }) {
  const label = done ? tr("Przywróć", "Restore") : tr("Zrobione, ukryj", "Done, hide");
  return (
    <button type="button" className={cx("round-btn", done ? "round-btn--restore" : "round-btn--finish")} aria-label={`${label}: ${title}`} title={label} onClick={() => onChange(!done)}>
      <span><Icon name={done ? "restore" : "close"} size={18} /></span>
    </button>
  );
}

/** Pills: one choice, or several when `selected` is a list. */
export function Chips<T extends string | number>({ options, selected, onSelect, label }: {
  options: { id: T; label: string }[];
  selected: T | readonly T[];
  onSelect: (id: NoInfer<T>) => void;
  label: string;
}) {
  return (
    <div className="pills" role="group" aria-label={label}>
      {options.map((o) => {
        const on = Array.isArray(selected) ? selected.includes(o.id) : selected === o.id;
        return (
          <button key={o.id} type="button" className={cx("pill", on && "pill--on")} aria-pressed={on} onClick={() => onSelect(o.id)}>
            {o.label}
          </button>
        );
      })}
    </div>
  );
}

/** A row of a list: icon, title with a second line, and a control or an arrow on the right. */
export function Row({ icon, title, meta, to, end, tone }: {
  icon: IconName;
  title: ReactNode;
  meta?: ReactNode;
  to?: string;
  end?: ReactNode;
  tone?: "overdue" | "finished";
}) {
  const body = (
    <>
      <span className="row__icon"><Icon name={icon} /></span>
      <span className="row__text">
        <span className="row__title">{title}</span>
        {meta && <span className={cx("row__meta", tone === "overdue" && "row__meta--overdue")}>{meta}</span>}
      </span>
      {to && !end && <Icon name="forward" size={18} />}
    </>
  );
  return (
    <div className={cx("row", tone === "finished" && "row--finished")}>
      {to ? <Link className="row__main" to={to}>{body}</Link> : <div className="row__main">{body}</div>}
      {end && <div className="row__end">{end}</div>}
    </div>
  );
}

/** Previous and next page of a long list. */
export function Pager({ page, pages, onChange }: { page: number; pages: number; onChange: (page: number) => void }) {
  if (pages < 2) return null;
  return (
    <nav className="pager" aria-label={tr("Strony", "Pages")}>
      <button type="button" className="icon-btn" disabled={page === 1} aria-label={tr("Poprzednia strona", "Previous page")} onClick={() => onChange(page - 1)}><Icon name="back" /></button>
      <span aria-live="polite">{tr("Strona", "Page")} {page} {tr("z", "of")} {pages}</span>
      <button type="button" className="icon-btn" disabled={page === pages} aria-label={tr("Następna strona", "Next page")} onClick={() => onChange(page + 1)}><Icon name="forward" /></button>
    </nav>
  );
}

/** Hidden finished entries: how many there are and a button to show them. */
export function FinishedToggle({ count, shown, onChange }: { count: number; shown: boolean; onChange: (shown: boolean) => void }) {
  if (count === 0) return null;
  return (
    <button type="button" className="finished-toggle" aria-expanded={shown} onClick={() => onChange(!shown)}>
      <Icon name="check" size={16} />
      {shown ? tr("Ukryj zakończone", "Hide finished") : tr("Pokaż zakończone", "Show finished")} ({count})
    </button>
  );
}

export function Fab({ to, onClick, label }: { to?: string; onClick?: () => void; label: string }) {
  return to
    ? <Link className="fab" to={to} aria-label={label}><Icon name="plus" size={26} /></Link>
    : <button type="button" className="fab" aria-label={label} onClick={onClick}><Icon name="plus" size={26} /></button>;
}

export function Empty({ icon, children }: { icon: IconName; children: ReactNode }) {
  return <div className="empty"><Icon name={icon} size={36} /><p>{children}</p></div>;
}

/** What to show before the first data arrives. */
export function LoadState({ error, reload }: { error: string | null; reload: () => void }) {
  if (!error) return <div className="page-loader" role="status"><span className="spinner spinner--lg" /><span>{tr("Ładowanie…", "Loading…")}</span></div>;
  return (
    <div className="empty" role="alert">
      <p>{error}</p>
      <button type="button" className="btn btn--secondary" onClick={reload}><span>{tr("Spróbuj ponownie", "Try again")}</span></button>
    </div>
  );
}
