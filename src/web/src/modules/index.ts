import { kanbanModule } from "./kanban";
import { remindersModule } from "./reminders";
import type { AppModule } from "./types";

/** Every tool of the application, in the order of the menu. */
export const modules: AppModule[] = [remindersModule, kanbanModule];
