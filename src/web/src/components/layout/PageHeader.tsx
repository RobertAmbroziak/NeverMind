import type { ReactNode } from "react";
import { Link } from "react-router-dom";
import { Icon } from "../ui/Icon";
import { tr } from "../../i18n";

export function PageHeader({ title, back, end }: { title: string; back?: string; end?: ReactNode }) {
  return (
    <header className="page-header">
      {back ? <Link to={back} className="icon-btn" aria-label={tr("Wstecz", "Back")}><Icon name="back" /></Link> : <span />}
      <h1>{title}</h1>
      <div className="page-header__end">{end}</div>
    </header>
  );
}
