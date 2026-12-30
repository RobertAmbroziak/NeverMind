import type { ReactNode } from "react";
import type { IconName } from "../components/ui/Icon";

/** One line of the home screen (mirrors HomeItem in Api/Modules/IAppModule.cs). */
export interface HomeItem {
  module: string;
  id: string;
  title: string;
  date: string;
  time: string | null;
  done: boolean;
  url: string;
  amount: number | null;
}

/**
 * An independent tool of the application. To add one: create a folder next to this file, export an AppModule
 * and add it to index.ts; on the server add a class implementing IAppModule with the same id.
 */
export interface AppModule {
  id: string;
  path: string;
  icon: IconName;
  label: () => string;
  /** The bar has room for about three modules; the others are reached from the home screen. */
  inNavigation: boolean;
  /** <Route> elements with absolute paths. */
  routes: ReactNode;
  /** Ticks an item off on the home screen. */
  setDone: (item: HomeItem, done: boolean) => Promise<void>;
}
