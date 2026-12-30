import { Fragment } from "react";
import { Route } from "react-router-dom";
import { tr } from "../../i18n";
import type { AppModule } from "../types";
import { kanbanApi } from "./api";
import { BoardPage } from "./BoardPage";
import { BoardsPage } from "./BoardsPage";
import { TaskPage } from "./TaskPage";

export const kanbanModule: AppModule = {
  id: "kanban",
  path: "/zadania",
  icon: "board",
  label: () => tr("Zadania (Kanban)", "Tasks (Kanban)"),
  inNavigation: true,
  routes: (
    <Fragment key="kanban">
      <Route path="/zadania" element={<BoardsPage />} />
      <Route path="/zadania/:boardId" element={<BoardPage />} />
      <Route path="/zadania/:boardId/:taskId" element={<TaskPage />} />
    </Fragment>
  ),
  setDone: (item, done) => kanbanApi.setDone(item.id, done),
};
