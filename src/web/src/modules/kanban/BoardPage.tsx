import { useEffect, useRef, useState, type FormEvent } from "react";
import { Link, useNavigate, useParams } from "react-router-dom";
import {
  closestCorners, DndContext, DragOverlay, KeyboardSensor, MouseSensor, TouchSensor, useDroppable, useSensor, useSensors,
  type DragEndEvent, type DragOverEvent,
} from "@dnd-kit/core";
import { arrayMove, SortableContext, sortableKeyboardCoordinates, useSortable, verticalListSortingStrategy } from "@dnd-kit/sortable";
import { CSS } from "@dnd-kit/utilities";
import { PageHeader } from "../../components/layout/PageHeader";
import { Alert } from "../../components/ui/Alert";
import { Button } from "../../components/ui/Button";
import { CheckBox, LoadState } from "../../components/ui/controls";
import { Icon } from "../../components/ui/Icon";
import { tr } from "../../i18n";
import { cx } from "../../lib/cx";
import { relativeDate, shortTime, toIsoDate } from "../../lib/dates";
import { errorMessage } from "../../lib/errors";
import { useLoad } from "../../lib/useLoad";
import { kanbanApi, type Column, type Task } from "./api";
import { BoardForm } from "./BoardsPage";

export function BoardPage() {
  const { boardId = "" } = useParams();
  const navigate = useNavigate();
  const { data, error, reload } = useLoad(() => kanbanApi.board(boardId), [boardId]);
  // Local copy, so a dragged card stays where it was dropped while the server is saving.
  const [columns, setColumns] = useState<Column[]>([]);
  const [dragged, setDragged] = useState<Task | null>(null);
  const [editing, setEditing] = useState(false);
  const [searching, setSearching] = useState(false);
  const [query, setQuery] = useState("");
  const [actionError, setActionError] = useState<string | null>(null);

  useEffect(() => {
    if (data) setColumns(data.columns);
  }, [data]);

  const sensors = useSensors(
    useSensor(MouseSensor, { activationConstraint: { distance: 6 } }),
    // On a phone hold the card for a moment; a quick swipe scrolls the board.
    useSensor(TouchSensor, { activationConstraint: { delay: 220, tolerance: 8 } }),
    useSensor(KeyboardSensor, { coordinateGetter: sortableKeyboardCoordinates }),
  );

  async function run(action: () => Promise<unknown>) {
    setActionError(null);
    try {
      await action();
    } catch (err) {
      setActionError(errorMessage(err));
    }
    reload();
  }

  const columnOf = (id: string) => columns.find((c) => c.id === id || c.tasks.some((t) => t.id === id));

  function onDragOver({ active, over }: DragOverEvent) {
    const from = columnOf(String(active.id));
    const to = over ? columnOf(String(over.id)) : undefined;
    if (!from || !to || from.id === to.id) return;
    const task = from.tasks.find((t) => t.id === active.id)!;
    const overIndex = to.tasks.findIndex((t) => t.id === over!.id);
    setColumns(columns.map((c) => {
      if (c.id === from.id) return { ...c, tasks: c.tasks.filter((t) => t.id !== task.id) };
      if (c.id === to.id) return { ...c, tasks: c.tasks.toSpliced(overIndex < 0 ? c.tasks.length : overIndex, 0, task) };
      return c;
    }));
  }

  function onDragEnd({ active, over }: DragEndEvent) {
    setDragged(null);
    const column = columnOf(String(active.id));
    if (!over || !column) {
      if (data) setColumns(data.columns);
      return;
    }
    const from = column.tasks.findIndex((t) => t.id === active.id);
    const overIndex = column.tasks.findIndex((t) => t.id === over.id);
    const index = overIndex < 0 ? from : overIndex;
    setColumns(columns.map((c) => (c.id === column.id ? { ...c, tasks: arrayMove(c.tasks, from, index) } : c)));
    void run(() => kanbanApi.moveTask(String(active.id), column.id, index));
  }

  if (!data) return <div className="page"><PageHeader title="" back="/zadania" /><LoadState error={error} reload={reload} /></div>;

  const phrase = query.trim().toLocaleLowerCase();
  const matches = (t: Task) => !phrase || `${t.title} ${t.note ?? ""}`.toLocaleLowerCase().includes(phrase);

  return (
    <div className="page page--wide">
      <PageHeader title={data.name} back="/zadania" end={
        <>
          <button type="button" className="icon-btn" aria-label={tr("Szukaj", "Search")} aria-expanded={searching} onClick={() => { setSearching(!searching); setQuery(""); }}><Icon name="search" /></button>
          <button type="button" className="icon-btn" aria-label={tr("Ustawienia tablicy", "Board settings")} aria-expanded={editing} onClick={() => setEditing(!editing)}><Icon name="more" /></button>
        </>
      } />
      {searching && <input className="field__input" type="search" autoFocus placeholder={tr("Szukaj zadania…", "Search tasks…")} aria-label={tr("Szukaj zadania", "Search tasks")} value={query} onChange={(e) => setQuery(e.target.value)} />}
      {editing && (
        <>
          <BoardForm initial={data} submitLabel={tr("Zapisz", "Save")} onCancel={() => setEditing(false)} onSubmit={async (name, icon) => {
            await kanbanApi.updateBoard(boardId, name, icon);
            setEditing(false);
            reload();
          }} />
          <div className="two">
            <Button variant="secondary" onClick={() => {
              const name = window.prompt(tr("Nazwa nowej kolumny", "Name of the new column"));
              if (name?.trim()) void run(() => kanbanApi.addColumn(boardId, name));
            }}>{tr("Dodaj kolumnę", "Add column")}</Button>
            <Button variant="danger" onClick={() => {
              if (!window.confirm(tr("Usunąć tablicę ze wszystkimi zadaniami?", "Delete the board with all its tasks?"))) return;
              kanbanApi.removeBoard(boardId).then(() => navigate("/zadania", { replace: true }), (err) => setActionError(errorMessage(err)));
            }}>{tr("Usuń tablicę", "Delete board")}</Button>
          </div>
        </>
      )}
      {actionError && <Alert tone="error">{actionError}</Alert>}

      <DndContext
        sensors={sensors}
        collisionDetection={closestCorners}
        onDragStart={({ active }) => setDragged(columnOf(String(active.id))?.tasks.find((t) => t.id === active.id) ?? null)}
        onDragOver={onDragOver}
        onDragEnd={onDragEnd}
        onDragCancel={() => { setDragged(null); setColumns(data.columns); }}
      >
        <div className="board">
          {columns.map((c) => (
            <ColumnView
              key={c.id}
              column={c}
              boardId={boardId}
              editing={editing}
              tasks={c.tasks.filter(matches)}
              dragDisabled={phrase !== ""}
              onAdd={(title) => run(() => kanbanApi.addTask(c.id, title))}
              onDone={(t, done) => void run(() => kanbanApi.setDone(t.id, done))}
              onRename={(name) => void run(() => kanbanApi.renameColumn(c.id, name))}
              onRemove={() => void run(() => kanbanApi.removeColumn(c.id))}
            />
          ))}
        </div>
        <DragOverlay>{dragged && <div className={cx("task task--overlay", `color--${dragged.color}`)}><span className="task__title">{dragged.title}</span></div>}</DragOverlay>
      </DndContext>
    </div>
  );
}

function ColumnView({ column, tasks, boardId, editing, dragDisabled, onAdd, onDone, onRename, onRemove }: {
  column: Column;
  tasks: Task[];
  boardId: string;
  editing: boolean;
  dragDisabled: boolean;
  onAdd: (title: string) => Promise<void>;
  onDone: (task: Task, done: boolean) => void;
  onRename: (name: string) => void;
  onRemove: () => void;
}) {
  const { setNodeRef, isOver } = useDroppable({ id: column.id });
  const [adding, setAdding] = useState(false);
  const [title, setTitle] = useState("");
  const input = useRef<HTMLInputElement>(null);

  async function add(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    if (!title.trim()) return;
    setTitle("");
    input.current?.focus(); // ready for the next one
    await onAdd(title);
  }

  return (
    <section className={cx("column", isOver && "column--over")} aria-label={column.name}>
      <header className="column__head">
        <h2 title={column.name}>{column.name}</h2>
        <span>{column.tasks.length}</span>
        {editing && (
          <>
            <button type="button" className="icon-btn" aria-label={`${tr("Zmień nazwę", "Rename")}: ${column.name}`} onClick={() => {
              const name = window.prompt(tr("Nazwa kolumny", "Column name"), column.name);
              if (name?.trim()) onRename(name);
            }}><Icon name="note" size={18} /></button>
            <button type="button" className="icon-btn" aria-label={`${tr("Usuń", "Delete")}: ${column.name}`} onClick={onRemove}><Icon name="trash" size={18} /></button>
          </>
        )}
      </header>
      <SortableContext items={tasks.map((t) => t.id)} strategy={verticalListSortingStrategy}>
        <ul className="column__tasks" ref={setNodeRef}>
          {tasks.map((t) => <TaskCard key={t.id} task={t} boardId={boardId} dragDisabled={dragDisabled} onDone={(done) => onDone(t, done)} />)}
        </ul>
      </SortableContext>
      {adding ? (
        <form onSubmit={add} className="column__add">
          <input ref={input} className="field__input" autoFocus maxLength={200} placeholder={tr("Nazwa zadania", "Task name")} aria-label={tr("Nazwa zadania", "Task name")} value={title} onChange={(e) => setTitle(e.target.value)} onBlur={() => { if (!title.trim()) setAdding(false); }} />
        </form>
      ) : (
        <button type="button" className="link-btn column__add" onClick={() => setAdding(true)}>+ {tr("Dodaj zadanie", "Add task")}</button>
      )}
    </section>
  );
}

function TaskCard({ task, boardId, dragDisabled, onDone }: { task: Task; boardId: string; dragDisabled: boolean; onDone: (done: boolean) => void }) {
  const { attributes, listeners, setNodeRef, transform, transition, isDragging } = useSortable({ id: task.id, disabled: dragDisabled });
  const overdue = !task.done && task.dueDate !== null && task.dueDate < toIsoDate(new Date());
  return (
    <li
      ref={setNodeRef}
      className={cx("task", `color--${task.color}`, task.done && "task--done", isDragging && "task--dragging")}
      style={{ transform: CSS.Transform.toString(transform), transition }}
      {...listeners}
    >
      <CheckBox checked={task.done} onChange={onDone} label={`${tr("Zrobione", "Done")}: ${task.title}`} />
      <Link to={`/zadania/${boardId}/${task.id}`} className="task__body" draggable={false}>
        <span className="task__title">{task.title}</span>
        {(task.dueDate || task.priority === "high") && (
          <span className={cx("row__meta", overdue && "row__meta--overdue")}>
            {task.priority === "high" && <span className="badge"><Icon name="flag" size={12} />{tr("Wysoki", "High")}</span>}
            {task.dueDate && <>{relativeDate(task.dueDate)}{task.dueTime && `, ${shortTime(task.dueTime)}`}</>}
          </span>
        )}
      </Link>
      <button type="button" className="task__handle" aria-label={`${tr("Przenieś", "Move")}: ${task.title}`} {...attributes}><Icon name="more" size={16} /></button>
    </li>
  );
}
