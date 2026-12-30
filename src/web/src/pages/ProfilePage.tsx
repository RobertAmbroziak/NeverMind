import { useState, type FormEvent } from "react";
import { Link } from "react-router-dom";
import { useAuth } from "../auth/AuthContext";
import { authApi } from "../auth/authApi";
import { PasswordChecklist, isPasswordStrong } from "../components/auth/PasswordChecklist";
import { PageHeader } from "../components/layout/PageHeader";
import { Alert } from "../components/ui/Alert";
import { Avatar } from "../components/ui/Avatar";
import { Button } from "../components/ui/Button";
import { Card } from "../components/ui/Card";
import { Field } from "../components/ui/Field";
import { errorMessage } from "../lib/errors";
import type { AuthResponse, UserDto } from "../lib/types";
import { PasswordField } from "./LoginPage";
import { tr } from "../i18n";

const PROVIDER_NAMES: Record<string, string> = { Google: "Google", Facebook: "Facebook" };

export function ProfilePage() {
  const { user, setUser, applySession, logout } = useAuth();
  const [error, setError] = useState<string | null>(null);
  if (!user) return null;

  function signOut() {
    if (user?.isGuest && !window.confirm(tr("Wylogowanie gościa oznacza utratę wszystkich danych. Wylogować mimo to?", "Signing out as a guest means losing all data. Sign out anyway?"))) return;
    void logout();
  }

  async function deleteAccount() {
    if (!window.confirm(tr("Usunąć konto ze wszystkimi przypomnieniami i zadaniami? Tego nie da się cofnąć.", "Delete the account with all reminders and tasks? This cannot be undone."))) return;
    try {
      await authApi.deleteAccount();
      await logout();
    } catch (err) {
      setError(errorMessage(err));
    }
  }

  return (
    <div className="page stack-lg">
      <PageHeader title={tr("Konto", "Account")} back="/ustawienia" />
      <header className="page-head">
        <Avatar name={user.displayName} src={user.pictureUrl} size="lg" />
        <div>
          <h2 className="page-title">{user.displayName}</h2>
          <p className="muted">{user.isGuest ? tr("Konto gościa", "Guest account") : user.email}</p>
        </div>
      </header>

      <ProfileForm
        initialName={user.displayName}
        onSaved={setUser}
      />

      {user.isGuest && (
        <Card title={tr("Zabezpiecz swoje dane", "Keep your data safe")}>
          <p className="muted">
            {tr("Dostęp do konta gościa ma tylko ta przeglądarka. Po wyczyszczeniu jej danych lub wylogowaniu nie da się go odzyskać.", "Only this browser can open a guest account. After clearing its data or signing out the account cannot be recovered.")}
          </p>
          <Link to="/rejestracja" className="btn btn--primary btn--block"><span>{tr("Załóż pełne konto", "Create a full account")}</span></Link>
          <Link to="/logowanie" className="btn btn--secondary btn--block"><span>{tr("Mam już konto", "I already have an account")}</span></Link>
        </Card>
      )}

      {!user.isGuest && !user.emailConfirmed && (
        <Alert tone="info">{tr("Potwierdź adres email linkiem z wiadomości. Bez tego nie zalogujesz się ponownie.", "Confirm your email with the link we sent. You cannot sign in again without it.")}</Alert>
      )}

      {!user.isGuest && <Card eyebrow={tr("Logowanie", "Sign-in")} title={tr("Hasło i metody logowania", "Password and sign-in methods")}>
        <div className="chips">
          <span className="chip chip--ok">
            {tr("Email i hasło", "Email and password")}
            {user.hasPassword ? "" : tr(" (brak hasła)", " (no password)")}
          </span>
          {user.providers.map((p) => (
            <span key={p} className="chip chip--ok">{PROVIDER_NAMES[p] ?? p}</span>
          ))}
        </div>

        {user.hasPassword ? (
          <ChangePasswordForm onChanged={applySession} />
        ) : (
          <div className="stack">
            <p className="muted">
              {tr("To konto założyłeś przez logowanie zewnętrzne. Ustaw hasło, aby logować się również emailem.", "You created this account with an external sign-in. Set a password to also sign in with your email.")}
            </p>
            <Link to={`/zapomnialem-hasla?email=${encodeURIComponent(user.email)}`} className="btn btn--secondary btn--block">
              <span>{tr("Ustaw hasło", "Set password")}</span>
            </Link>
          </div>
        )}
      </Card>}

      <Card title={tr("Sesja i dane", "Session and data")}>
        <Button variant="secondary" block onClick={signOut}>{tr("Wyloguj się", "Sign out")}</Button>
        <Button variant="danger" block onClick={() => void deleteAccount()}>{tr("Usuń konto i wszystkie dane", "Delete account and all data")}</Button>
        {error && <Alert tone="error">{error}</Alert>}
      </Card>
    </div>
  );
}

function ProfileForm({ initialName, onSaved }: { initialName: string; onSaved: (user: UserDto) => void }) {
  const [name, setName] = useState(initialName);
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState<{ tone: "success" | "error"; text: string } | null>(null);

  async function onSubmit(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    setBusy(true);
    setMessage(null);
    try {
      const updated = await authApi.updateProfile(name.trim());
      onSaved(updated);
      setMessage({ tone: "success", text: tr("Zapisano.", "Saved.") });
    } catch (err) {
      setMessage({ tone: "error", text: errorMessage(err) });
    } finally {
      setBusy(false);
    }
  }

  return (
    <Card eyebrow={tr("Dane", "Details")} title={tr("Nazwa wyświetlana", "Display name")}>
      <form className="stack" onSubmit={onSubmit}>
        <Field label={tr("Jak mamy się do Ciebie zwracać?", "What should we call you?")} name="displayName" maxLength={60} value={name} onChange={(e) => setName(e.target.value)} required />
        {message && <Alert tone={message.tone === "success" ? "success" : "error"}>{message.text}</Alert>}
        <Button type="submit" loading={busy} disabled={name.trim().length === 0 || name.trim() === initialName}>
          {tr("Zapisz", "Save")}
        </Button>
      </form>
    </Card>
  );
}

function ChangePasswordForm({ onChanged }: { onChanged: (session: AuthResponse) => void }) {
  const [current, setCurrent] = useState("");
  const [next, setNext] = useState("");
  const [confirm, setConfirm] = useState("");
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState<{ tone: "success" | "error"; text: string } | null>(null);

  const mismatch = confirm.length > 0 && confirm !== next;

  async function onSubmit(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    if (!isPasswordStrong(next) || mismatch) return;
    setBusy(true);
    setMessage(null);
    try {
      const session = await authApi.changePassword(current, next);
      onChanged(session);
      setCurrent("");
      setNext("");
      setConfirm("");
      setMessage({ tone: "success", text: tr("Hasło zmienione. Na innych urządzeniach trzeba zalogować się ponownie.", "Password changed. You will need to sign in again on other devices.") });
    } catch (err) {
      setMessage({ tone: "error", text: errorMessage(err) });
    } finally {
      setBusy(false);
    }
  }

  return (
    <form className="stack" onSubmit={onSubmit} noValidate>
      <PasswordField label={tr("Obecne hasło", "Current password")} name="current" autoComplete="current-password" value={current} onChange={setCurrent} />
      <PasswordField label={tr("Nowe hasło", "New password")} name="next" autoComplete="new-password" value={next} onChange={setNext} />
      <PasswordChecklist value={next} />
      <Field
        label={tr("Powtórz nowe hasło", "Repeat new password")}
        name="confirm"
        type="password"
        autoComplete="new-password"
        value={confirm}
        onChange={(e) => setConfirm(e.target.value)}
        error={mismatch ? tr("Hasła nie są takie same.", "The passwords do not match.") : undefined}
      />
      {message && <Alert tone={message.tone === "success" ? "success" : "error"}>{message.text}</Alert>}
      <Button type="submit" loading={busy} disabled={!current || !isPasswordStrong(next) || mismatch}>
        {tr("Zmień hasło", "Change password")}
      </Button>
    </form>
  );
}
