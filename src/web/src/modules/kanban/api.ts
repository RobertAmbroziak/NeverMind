import { request } from "../../lib/api";

export type Priority = "low" | "normal" | "high";

export const TASK_COLORS = ["none", "red", "orange", "yellow", "green", "blue", "purple"] as const;
export type TaskColor = (typeof TASK_COLORS)[number];

export interface BoardSummary {
  id: string;
  name: string;
  icon: string;
  openTasks: number;
}

export interface Task {
  id: string;
  columnId: string;
  title: string;
  note: string | null;
  dueDate: string | null;
  dueTime: string | null;
  priority: Priority;
  color: TaskColor;
  done: boolean;
}

export interface Column {
  id: string;
  name: string;
  isDoneColumn: boolean;
  tasks: Task[];
}

export interface Board {
  id: string;
  name: string;
  icon: string;
  columns: Column[];
}

export type TaskInput = Pick<Task, "title" | "note" | "dueDate" | "dueTime" | "priority" | "color">;

const base = "/api/kanban";

export const kanbanApi = {
  boards: () => request<BoardSummary[]>(`${base}/boards`, { auth: true }),
  board: (id: string) => request<Board>(`${base}/boards/${id}`, { auth: true }),
  createBoard: (name: string, icon: string) => request<Board>(`${base}/boards`, { method: "POST", auth: true, body: { name, icon } }),
  updateBoard: (id: string, name: string, icon: string) => request<Board>(`${base}/boards/${id}`, { method: "PUT", auth: true, body: { name, icon } }),
  removeBoard: (id: string) => request<void>(`${base}/boards/${id}`, { method: "DELETE", auth: true }),
  addColumn: (boardId: string, name: string) => request<Board>(`${base}/boards/${boardId}/columns`, { method: "POST", auth: true, body: { name } }),
  renameColumn: (id: string, name: string) => request<void>(`${base}/columns/${id}`, { method: "PUT", auth: true, body: { name } }),
  removeColumn: (id: string) => request<void>(`${base}/columns/${id}`, { method: "DELETE", auth: true }),
  addTask: (columnId: string, title: string) => request<Task>(`${base}/tasks`, { method: "POST", auth: true, body: { columnId, title } }),
  updateTask: (id: string, body: TaskInput) => request<Task>(`${base}/tasks/${id}`, { method: "PUT", auth: true, body }),
  removeTask: (id: string) => request<void>(`${base}/tasks/${id}`, { method: "DELETE", auth: true }),
  moveTask: (id: string, columnId: string, index: number) => request<void>(`${base}/tasks/${id}/move`, { method: "PUT", auth: true, body: { columnId, index } }),
  setDone: (id: string, done: boolean) => request<void>(`${base}/tasks/${id}/done`, { method: done ? "PUT" : "DELETE", auth: true }),
};
