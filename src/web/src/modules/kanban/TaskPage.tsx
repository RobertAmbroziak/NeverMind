import { useState, type FormEvent } from "react";
import { useNavigate, useParams } from "react-router-dom";
import { PageHeader } from "../../components/layout/PageHeader";
import { Alert } from "../../components/ui/Alert";
import { Button } from "../../components/ui/Button";
import { CheckBox, Chips, Empty, LoadState } from "../../components/ui/controls";
import { Field } from "../../components/ui/Field";
import { TimeField } from "../../components/ui/TimeField";
import { Icon } from "../../components/ui/Icon";
import { cx } from "../../lib/cx";
import { tr } from "../../i18n";
import { shortTime } from "../../lib/dates";
import { errorMessage } from "../../lib/errors";
import { useLoad } from "../../lib/useLoad";
import { kanbanApi, TASK_COLORS, type Board, type Task, type TaskColor } from "./api";

const colorName = (color: TaskColor) => ({
  none: tr("Bez koloru", "No colour"),
  red: tr("Czerwony", "Red"),
  orange: tr("Pomarańczowy", "Orange"),
  yellow: tr("Żółty", "Yellow"),
  green: tr("Zielony", "Green"),
  blue: tr("Niebieski", "Blue"),
  purple: tr("Fioletowy", "Purple"),
})[color];

export function TaskPage() {
  const { boardId = "", taskId = "" } = useParams();
  const { data, error, reload } = useLoad(() => kanbanApi.board(boardId), [boardId]);
  const task = data?.columns.flatMap((c) => c.tasks).find((t) => t.id === taskId);
  return (
    <div className="page">
      <PageHeader title={tr("Szczegóły zadania", "Task details")} back={`/zadania/${boardId}`} />
      {!data ? <LoadState error={error} reload={reload} />
        : task ? <TaskForm key={task.id} board={data} task={task} />
        : <Empty icon="board">{tr("Tego zadania już nie ma.", "This task no longer exists.")}</Empty>}
    </div>
  );
}

function TaskForm({ board, task }: { board: Board; task: Task }) {
  const navigate = useNavigate();
  const [title, setTitle] = useState(task.title);
  const [note, setNote] = useState(task.note ?? "");
  const [dueDate, setDueDate] = useState(task.dueDate ?? "");
  const [dueTime, setDueTime] = useState(task.dueTime ? shortTime(task.dueTime) : "");
  const [priority, setPriority] = useState(task.priority);
  const [color, setColor] = useState(task.color);
  const [columnId, setColumnId] = useState(task.columnId);
  const [done, setDone] = useState(task.done);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const back = () => navigate(`/zadania/${board.id}`, { replace: true });

  async function run(action: () => Promise<void>) {
    setBusy(true);
    setError(null);
    try {
      await action();
      back();
    } catch (err) {
      setError(errorMessage(err));
      setBusy(false);
    }
  }

  function save(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    void run(async () => {
      await kanbanApi.updateTask(task.id, { title, note, dueDate: dueDate || null, dueTime: dueDate && dueTime ? `${dueTime}:00` : null, priority, color });
      if (columnId !== task.columnId) await kanbanApi.moveTask(task.id, columnId, 1_000_000);
      else if (done !== task.done) await kanbanApi.setDone(task.id, done);
    });
  }

  /** The tick and the "done" column mean the same thing, so they change together. */
  function changeDone(value: boolean) {
    setDone(value);
    const current = board.columns.find((c) => c.id === columnId);
    const target = board.columns.find((c) => c.isDoneColumn === value);
    if (target && current?.isDoneColumn !== value) setColumnId(target.id);
  }

  function changeColumn(id: string) {
    const from = board.columns.find((c) => c.id === columnId);
    const to = board.columns.find((c) => c.id === id);
    setColumnId(id);
    if (to?.isDoneColumn) setDone(true);
    else if (from?.isDoneColumn) setDone(false);
  }

  return (
    <form className="stack-lg" onSubmit={save}>
      <div className="task-title">
        <CheckBox checked={done} onChange={changeDone} label={tr("Zrobione", "Done")} />
        <input className="field__input" aria-label={tr("Tytuł", "Title")} value={title} maxLength={200} required onChange={(e) => setTitle(e.target.value)} />
      </div>
      <div className="two">
        <Field label={tr("Termin", "Due date")} type="date" value={dueDate} onChange={(e) => setDueDate(e.target.value)} />
        <TimeField label={tr("Godzina", "Time")} value={dueTime} disabled={!dueDate} onChange={setDueTime} />
      </div>
      <fieldset className="group">
        <legend>{tr("Priorytet", "Priority")}</legend>
        <Chips label={tr("Priorytet", "Priority")} selected={priority} onSelect={setPriority} options={[
          { id: "low", label: tr("Niski", "Low") },
          { id: "normal", label: tr("Normalny", "Normal") },
          { id: "high", label: tr("Wysoki", "High") },
        ]} />
      </fieldset>
      <fieldset className="group">
        <legend>{tr("Kolor", "Colour")}: {colorName(color).toLowerCase()}</legend>
        <div className="colors" role="group" aria-label={tr("Kolor", "Colour")}>
          {TASK_COLORS.map((c) => (
            <button key={c} type="button" className={cx("color", `color--${c}`)} aria-pressed={c === color} aria-label={colorName(c)} title={colorName(c)} onClick={() => setColor(c)}>
              {c === color && <Icon name="check" size={18} />}
            </button>
          ))}
        </div>
      </fieldset>
      <fieldset className="group">
        <legend>{tr("Kolumna", "Column")} ({board.name})</legend>
        <Chips label={tr("Kolumna", "Column")} selected={columnId} onSelect={changeColumn} options={board.columns.map((c) => ({ id: c.id, label: c.name }))} />
      </fieldset>
      <label className="field">
        <span className="field__label">{tr("Notatka", "Note")}</span>
        <textarea className="field__input" rows={5} maxLength={4000} value={note} onChange={(e) => setNote(e.target.value)} />
      </label>
      {error && <Alert tone="error">{error}</Alert>}
      <Button type="submit" block loading={busy}>{tr("Zapisz", "Save")}</Button>
      <Button variant="danger" block disabled={busy} icon={<Icon name="trash" size={18} />} onClick={() => {
        if (window.confirm(tr("Usunąć to zadanie?", "Delete this task?"))) void run(() => kanbanApi.removeTask(task.id));
      }}>{tr("Usuń zadanie", "Delete task")}</Button>
    </form>
  );
}
