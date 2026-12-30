import { useState, type FormEvent } from "react";
import { useNavigate } from "react-router-dom";
import { PageHeader } from "../../components/layout/PageHeader";
import { Alert } from "../../components/ui/Alert";
import { Button } from "../../components/ui/Button";
import { Empty, Fab, LoadState, Row } from "../../components/ui/controls";
import { Field } from "../../components/ui/Field";
import { Icon, isIconName, type IconName } from "../../components/ui/Icon";
import { getLang, tr } from "../../i18n";
import { cx } from "../../lib/cx";
import { plural } from "../../lib/dates";
import { errorMessage } from "../../lib/errors";
import { useLoad } from "../../lib/useLoad";
import { kanbanApi } from "./api";

/** The same names are accepted by the server (KanbanModule.Icons). */
const BOARD_ICONS: IconName[] = ["folder", "home", "hammer", "briefcase", "cart", "heart", "star", "car"];

export function BoardsPage() {
  const { data, error, reload } = useLoad(kanbanApi.boards, []);
  const [adding, setAdding] = useState(false);
  const navigate = useNavigate();
  const count = (n: number) => `${n} ${getLang() === "en" ? (n === 1 ? "task" : "tasks") : plural(n, "zadanie", "zadania", "zadań")}`;

  return (
    <div className="page">
      <PageHeader title={tr("Zadania (Kanban)", "Tasks (Kanban)")} back="/" />
      {adding && (
        <BoardForm submitLabel={tr("Utwórz tablicę", "Create board")} onCancel={() => setAdding(false)} onSubmit={async (name, icon) => {
          navigate(`/zadania/${(await kanbanApi.createBoard(name, icon)).id}`);
        }} />
      )}
      {!data ? <LoadState error={error} reload={reload} /> : data.length === 0 && !adding ? (
        <Empty icon="board">{tr("Utwórz pierwszą tablicę przyciskiem +, np. „Dom” albo „Remont”.", "Create the first board with the + button, e.g. “Home” or “Renovation”.")}</Empty>
      ) : (
        <div className="list">
          {data.map((b) => <Row key={b.id} icon={isIconName(b.icon) ? b.icon : "folder"} title={b.name} meta={count(b.openTasks)} to={`/zadania/${b.id}`} />)}
        </div>
      )}
      {!adding && <Fab onClick={() => setAdding(true)} label={tr("Nowa tablica", "New board")} />}
    </div>
  );
}

export function BoardForm({ initial, submitLabel, onSubmit, onCancel }: {
  initial?: { name: string; icon: string };
  submitLabel: string;
  onSubmit: (name: string, icon: string) => Promise<void>;
  onCancel: () => void;
}) {
  const [name, setName] = useState(initial?.name ?? "");
  const [icon, setIcon] = useState(initial?.icon ?? "folder");
  const [error, setError] = useState<string | null>(null);

  async function submit(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    setError(null);
    try {
      await onSubmit(name, icon);
    } catch (err) {
      setError(errorMessage(err));
    }
  }

  return (
    <form className="card stack" onSubmit={submit}>
      <Field label={tr("Nazwa tablicy", "Board name")} value={name} maxLength={100} required autoFocus onChange={(e) => setName(e.target.value)} />
      <div className="pills" role="group" aria-label={tr("Ikona", "Icon")}>
        {BOARD_ICONS.map((i) => (
          <button key={i} type="button" className={cx("pill pill--icon", i === icon && "pill--on")} aria-pressed={i === icon} aria-label={i} onClick={() => setIcon(i)}><Icon name={i} size={20} /></button>
        ))}
      </div>
      {error && <Alert tone="error">{error}</Alert>}
      <div className="two">
        <Button variant="secondary" onClick={onCancel}>{tr("Anuluj", "Cancel")}</Button>
        <Button type="submit" disabled={!name.trim()}>{submitLabel}</Button>
      </div>
    </form>
  );
}
