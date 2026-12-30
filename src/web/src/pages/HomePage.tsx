import { useState } from "react";
import { Link } from "react-router-dom";
import { useAuth } from "../auth/AuthContext";
import { ApkUpdateBanner } from "../components/InstallApp";
import { PushBanner } from "../components/PushBanner";
import { Alert } from "../components/ui/Alert";
import { Avatar } from "../components/ui/Avatar";
import { CheckBox, Empty, FinishedToggle, LoadState } from "../components/ui/controls";
import { Icon } from "../components/ui/Icon";
import { tr } from "../i18n";
import { request } from "../lib/api";
import { cx } from "../lib/cx";
import { money, relativeDate, shortTime } from "../lib/dates";
import { errorMessage } from "../lib/errors";
import { useLoad } from "../lib/useLoad";
import { modules } from "../modules";
import type { HomeItem } from "../modules/types";

interface HomeDto {
  today: string;
  counts: Record<string, number>;
  items: HomeItem[];
}

export function HomePage() {
  const { user } = useAuth();
  const { data, error, reload } = useLoad(() => request<HomeDto>("/api/home", { auth: true }), []);
  const [showDone, setShowDone] = useState(false);
  const [actionError, setActionError] = useState<string | null>(null);

  async function setDone(item: HomeItem, done: boolean) {
    setActionError(null);
    try {
      await modules.find((m) => m.id === item.module)?.setDone(item, done);
    } catch (err) {
      setActionError(errorMessage(err));
    }
    reload();
  }

  const name = user && !user.isGuest ? `, ${user.displayName.split(" ")[0]}` : "";
  const list = (items: HomeItem[]) => (
    <ul className="list">
      {items.map((i) => <HomeRow key={`${i.id}-${i.date}`} item={i} today={data!.today} onDone={(done) => void setDone(i, done)} />)}
    </ul>
  );

  return (
    <div className="page">
      <header className="hello">
        <div>
          <h1>{tr("Cześć", "Hi")}{name}! <span aria-hidden="true">👋</span></h1>
          <p className="muted">{tr("Co dziś ogarniamy?", "What are we doing today?")}</p>
        </div>
        <Link to="/profil" className="hello__account" aria-label={tr("Konto", "Account")}>
          {user?.isGuest ? <Icon name="user" /> : <Avatar name={user?.displayName ?? ""} src={user?.pictureUrl} />}
        </Link>
      </header>

      <ApkUpdateBanner />
      <PushBanner />

      <div className="tiles">
        {modules.map((m, i) => (
          <Link key={m.id} to={m.path} className={cx("tile", i === 0 && "tile--accent")}>
            <Icon name={m.icon} size={30} />
            <span className="tile__label">{m.label()}</span>
            <span className="tile__count">{data?.counts[m.id] ?? "–"}<Icon name="forward" size={18} /></span>
          </Link>
        ))}
      </div>

      {actionError && <Alert tone="error">{actionError}</Alert>}
      {!data ? <LoadState error={error} reload={reload} /> : (() => {
        const visible = data.items.filter((i) => showDone || !i.done);
        const now = visible.filter((i) => i.date <= data.today);
        const later = visible.filter((i) => i.date > data.today);
        return (
          <>
            <section>
              <h2 className="section-title">{tr("Na dziś", "Today")}</h2>
              {now.length > 0 ? list(now) : <Empty icon="check">{tr("Na dziś wszystko ogarnięte.", "All done for today.")}</Empty>}
            </section>
            {later.length > 0 && (
              <section>
                <h2 className="section-title">{tr("Najbliższe 7 dni", "Next 7 days")}</h2>
                {list(later)}
              </section>
            )}
            <FinishedToggle count={data.items.filter((i) => i.done).length} shown={showDone} onChange={setShowDone} />
          </>
        );
      })()}
    </div>
  );
}

function HomeRow({ item, today, onDone }: { item: HomeItem; today: string; onDone: (done: boolean) => void }) {
  const overdue = !item.done && item.date < today;
  return (
    <li className={cx("row", item.done && "row--done")}>
      <CheckBox checked={item.done} onChange={onDone} label={`${tr("Zrobione", "Done")}: ${item.title}`} />
      <Link className="row__main" to={item.url}>
        <span className="row__text">
          <span className="row__title">{item.title}</span>
          <span className={cx("row__meta", overdue && "row__meta--overdue")}>
            <Icon name={overdue ? "clock" : "bell"} size={14} />
            {overdue && `${tr("Zaległe", "Overdue")}: `}{relativeDate(item.date, today)}{item.time && `, ${shortTime(item.time)}`}
          </span>
        </span>
        {item.amount !== null && <span className="row__amount">{money(item.amount)}</span>}
      </Link>
    </li>
  );
}
