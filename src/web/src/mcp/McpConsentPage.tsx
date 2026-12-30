import { useState } from "react";
import { Link, useLocation, useSearchParams } from "react-router-dom";
import { useAuth } from "../auth/AuthContext";
import { PageHeader } from "../components/layout/PageHeader";
import { Alert } from "../components/ui/Alert";
import { Button } from "../components/ui/Button";
import { Card } from "../components/ui/Card";
import { LoadState } from "../components/ui/controls";
import { tr } from "../i18n";
import { ApiError } from "../lib/api";
import { errorMessage } from "../lib/errors";
import { useLoad } from "../lib/useLoad";
import { decideMcpOAuth, getMcpOAuthRequest } from "./api";

/**
 * OAuth consent for an AI assistant. The API redirects here from /oauth/authorize; the page is behind
 * RequireAuth, so the user signs in first when needed and comes back.
 */
export function McpConsentPage() {
  const { user } = useAuth();
  const { pathname, search } = useLocation();
  const [params] = useSearchParams();
  const requestId = params.get("request") ?? "";
  // An expired request (404) is an answer, not a failure worth retrying.
  const { data, error, reload } = useLoad(async () => {
    try {
      return { request: await getMcpOAuthRequest(requestId) };
    } catch (err) {
      if (err instanceof ApiError && err.status === 404) return { request: null };
      throw err;
    }
  }, [requestId]);
  const [busy, setBusy] = useState(false);
  const [actionError, setActionError] = useState<string | null>(null);

  async function decide(approve: boolean) {
    setBusy(true);
    setActionError(null);
    try {
      window.location.assign((await decideMcpOAuth(requestId, approve)).redirectUrl);
    } catch (err) {
      setActionError(errorMessage(err));
      setBusy(false);
    }
  }

  const request = data?.request;
  return (
    <div className="page">
      <PageHeader title={tr("Dostęp dla asystenta AI", "Access for an AI assistant")} />
      {!data && <LoadState error={error} reload={reload} />}
      {data && !request && !busy && (
        <Alert tone="error">{tr("Prośba o dostęp wygasła albo jest nieważna. Rozpocznij łączenie ponownie w aplikacji AI.", "The access request has expired or is invalid. Start connecting again in the AI app.")}</Alert>
      )}
      {request && (
        <Card title={tr(`${request.clientName} prosi o dostęp`, `${request.clientName} is asking for access`)}>
          <p>{tr("Konto", "Account")}: <strong>{user?.displayName}</strong>{!user?.isGuest && ` (${user?.email})`}</p>
          {user?.isGuest && (
            <Alert tone="info">
              <p>{tr("To konto gościa z tej przeglądarki. Jeśli masz już swoje konto, najpierw się zaloguj.", "This is the guest account of this browser. If you already have an account, sign in first.")}</p>
              <Link to={`/logowanie?next=${encodeURIComponent(pathname + search)}`}>{tr("Zaloguj się", "Sign in")}</Link>
            </Alert>
          )}
          <p className="muted">{tr("Aplikacja będzie mogła:", "The app will be able to:")}</p>
          <ul className="bullets">
            <li>{tr("odczytywać Twoje tablice i zadania", "read your boards and tasks")}</li>
            {request.scopes.includes("nevermind.write") && <li>{tr("tworzyć, zmieniać i usuwać tablice oraz zadania", "create, change and delete boards and tasks")}</li>}
          </ul>
          {!request.scopes.includes("nevermind.write") && (
            <Alert tone="info">{tr("Ta aplikacja prosi tylko o odczyt. Nie utworzy zadań.", "This app asks for read access only. It will not create tasks.")}</Alert>
          )}
          <p className="muted">
            {tr("Po decyzji wrócisz do", "After your decision you return to")} <strong>{request.redirectHost}</strong>.{" "}
            {tr("Zezwól tylko wtedy, gdy łączenie rozpoczęto przed chwilą na Twoje polecenie. Zgodę cofniesz w Ustawieniach → Asystenci AI.", "Allow only if you have just started connecting yourself. Revoke the consent in Settings → AI assistants.")}
          </p>
          {actionError && <Alert tone="error">{actionError}</Alert>}
          <div className="two">
            <Button variant="secondary" disabled={busy} onClick={() => void decide(false)}>{tr("Odmów", "Deny")}</Button>
            <Button disabled={busy} onClick={() => void decide(true)}>{tr("Zezwól", "Allow")}</Button>
          </div>
        </Card>
      )}
    </div>
  );
}
