import { Fragment } from "react";
import { Route } from "react-router-dom";
import { tr } from "../../i18n";
import type { AppModule } from "../types";
import { remindersApi } from "./api";
import { DefaultsPage } from "./DefaultsPage";
import { ReminderFormPage } from "./ReminderFormPage";
import { ReminderPage } from "./ReminderPage";
import { RemindersPage } from "./RemindersPage";

export const remindersModule: AppModule = {
  id: "reminders",
  path: "/przypomnienia",
  icon: "bell",
  label: () => tr("Przypomnienia", "Reminders"),
  inNavigation: true,
  routes: (
    <Fragment key="reminders">
      <Route path="/przypomnienia" element={<RemindersPage />} />
      <Route path="/przypomnienia/nowe" element={<ReminderFormPage />} />
      <Route path="/przypomnienia/domyslne" element={<DefaultsPage />} />
      <Route path="/przypomnienia/:id" element={<ReminderPage />} />
      <Route path="/przypomnienia/:id/edycja" element={<ReminderFormPage />} />
    </Fragment>
  ),
  setDone: (item, done) => remindersApi.setDone(item.id, item.date, done),
};
