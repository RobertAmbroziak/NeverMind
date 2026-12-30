import { useState, type FormEvent } from "react";
import { PageHeader } from "../components/layout/PageHeader";
import { Alert } from "../components/ui/Alert";
import { Button } from "../components/ui/Button";
import { Card } from "../components/ui/Card";
import { LoadState, Switch } from "../components/ui/controls";
import { Field } from "../components/ui/Field";
import { locale, tr } from "../i18n";
import { errorMessage } from "../lib/errors";
import { useLoad } from "../lib/useLoad";
import {
  createMcpToken, disconnectMcpClient, getMcpClients, getMcpInfo, getMcpInstructions, getMcpTokens, revokeMcpToken, saveMcpInstructions,
} from "./api";

/** Settings → AI assistants: server address, connected apps, instructions and manual tokens. */
export function AiIntegrationsPage() {
  const { data, error, reload } = useLoad(getMcpInfo, []);
  return (
    <div className="page">
      <PageHeader title={tr("Asystenci AI", "AI assistants")} back="/ustawienia" />
      <p className="muted">
        {tr("Połącz ChatGPT lub Claude i twórz tablice oraz zadania zwykłym zdaniem, np. „Zrób tablicę Remont łazienki i rozpisz zadania”.",
          "Connect ChatGPT or Claude and create boards and tasks in plain words, e.g. “Make a Bathroom renovation board and list the tasks”.")}
      </p>
      {!data ? <LoadState error={error} reload={reload} /> : data.serverUrl ? (
        <>
          <ServerCard serverUrl={data.serverUrl} />
          <ClientsCard />
          <InstructionsCard />
          <TokensCard serverUrl={data.serverUrl} />
        </>
      ) : (
        <Alert tone="info">{tr("Integracja jest wyłączona na tym serwerze (Mcp__Enabled=false).", "The integration is turned off on this server (Mcp__Enabled=false).")}</Alert>
      )}
    </div>
  );
}

function CopyBox({ text }: { text: string }) {
  const [copied, setCopied] = useState(false);
  async function copy() {
    // Without clipboard access the text is still there to select by hand.
    await navigator.clipboard.writeText(text).then(() => setCopied(true), () => {});
    window.setTimeout(() => setCopied(false), 1500);
  }
  return (
    <div className="copy">
      <code>{text}</code>
      <button type="button" className="btn btn--secondary btn--small" onClick={() => void copy()}><span>{copied ? tr("Skopiowano", "Copied") : tr("Kopiuj", "Copy")}</span></button>
    </div>
  );
}

function ServerCard({ serverUrl }: { serverUrl: string }) {
  const isLocal = serverUrl.startsWith("http://");
  return (
    <Card title={tr("Adres serwera MCP", "MCP server address")}>
      <CopyBox text={serverUrl} />
      {isLocal && (
        <Alert tone="info">
          {tr("To adres lokalny. Zadziała z Claude Code na tym komputerze. ChatGPT i Claude w przeglądarce lub telefonie wymagają publicznego adresu HTTPS.",
            "This is a local address. It works with Claude Code on this computer. ChatGPT and Claude in a browser or on a phone need a public HTTPS address.")}
        </Alert>
      )}
      <div>
        <details className="howto">
          <summary>ChatGPT</summary>
          <ol>
            <li>{tr("W przeglądarce: Ustawienia → Aplikacje i konektory → Ustawienia zaawansowane → włącz tryb dewelopera.", "In a browser: Settings → Apps & Connectors → Advanced settings → turn on developer mode.")}</li>
            <li>{tr("Utwórz konektor: nazwa NeverMind, adres jak wyżej, uwierzytelnianie OAuth.", "Create a connector: name NeverMind, the address above, OAuth authentication.")}</li>
            <li>{tr("Na stronie zgody NeverMind kliknij „Zezwól”.", "On the NeverMind consent page click “Allow”.")}</li>
          </ol>
        </details>
        <details className="howto">
          <summary>Claude</summary>
          <ol>
            <li>{tr("Ustawienia → Konektory → Dodaj własny konektor.", "Settings → Connectors → Add custom connector.")}</li>
            <li>{tr("Wpisz nazwę NeverMind i adres jak wyżej, potem kliknij „Połącz”.", "Enter the name NeverMind and the address above, then click “Connect”.")}</li>
            <li>{tr("Na stronie zgody NeverMind kliknij „Zezwól”.", "On the NeverMind consent page click “Allow”.")}</li>
          </ol>
        </details>
        <details className="howto">
          <summary>Claude Code</summary>
          <ol>
            <li>{tr("Uruchom w terminalu:", "Run in a terminal:")} <code>claude mcp add --transport http nevermind {serverUrl}</code></li>
            <li>{tr("W Claude Code wpisz /mcp, wybierz nevermind i „Authenticate”.", "In Claude Code type /mcp, pick nevermind and “Authenticate”.")}</li>
          </ol>
        </details>
      </div>
    </Card>
  );
}

function ClientsCard() {
  const { data, error, reload } = useLoad(getMcpClients, []);
  const [actionError, setActionError] = useState<string | null>(null);

  async function disconnect(id: string, name: string) {
    if (!window.confirm(tr(`Odłączyć „${name}”?`, `Disconnect “${name}”?`))) return;
    setActionError(null);
    try {
      await disconnectMcpClient(id);
    } catch (err) {
      setActionError(errorMessage(err));
    }
    reload();
  }

  return (
    <Card title={tr("Połączone aplikacje", "Connected apps")}>
      {actionError && <Alert tone="error">{actionError}</Alert>}
      {!data ? <LoadState error={error} reload={reload} /> : data.length === 0 ? <p className="muted">{tr("Jeszcze żadnej.", "None yet.")}</p> : data.map((c) => (
        <div key={c.clientId} className="plain-row">
          <span className="row__text">
            <span className="row__title">{c.clientName}</span>
            {c.connectedAtUtc && <span className="row__meta">{tr("Połączono", "Connected")} {new Date(c.connectedAtUtc).toLocaleDateString(locale())}</span>}
          </span>
          <Button variant="ghost" onClick={() => void disconnect(c.clientId, c.clientName)}>{tr("Odłącz", "Disconnect")}</Button>
        </div>
      ))}
    </Card>
  );
}

function InstructionsCard() {
  const { data, error, reload } = useLoad(getMcpInstructions, []);
  return (
    <Card title={tr("Instrukcje dla asystenta", "Instructions for the assistant")}>
      {data ? <InstructionsForm initial={data.instructions ?? ""} /> : <LoadState error={error} reload={reload} />}
    </Card>
  );
}

function InstructionsForm({ initial }: { initial: string }) {
  const [value, setValue] = useState(initial);
  const [saved, setSaved] = useState(initial);
  const [error, setError] = useState<string | null>(null);

  async function save(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    setError(null);
    try {
      await saveMcpInstructions(value);
      setSaved(value);
    } catch (err) {
      setError(errorMessage(err));
    }
  }

  return (
    <form className="stack" onSubmit={save}>
      <textarea
        className="field__input"
        rows={4}
        maxLength={2000}
        aria-label={tr("Instrukcje", "Instructions")}
        placeholder={tr("Np. Zakupy zawsze na tablicę Dom. Zapisuj bez pytania o potwierdzenie.", "E.g. Shopping always goes to the Home board. Save without asking for confirmation.")}
        value={value}
        onChange={(e) => setValue(e.target.value)}
      />
      <p className="field__hint">{tr("Opcjonalne. Asystent czyta je przed pracą. Nie wpisuj haseł.", "Optional. The assistant reads them before it starts. Do not enter passwords.")}</p>
      {error && <Alert tone="error">{error}</Alert>}
      <Button type="submit" variant="secondary" disabled={value === saved}>{tr("Zapisz instrukcje", "Save instructions")}</Button>
    </form>
  );
}

function TokensCard({ serverUrl }: { serverUrl: string }) {
  const { data, error, reload } = useLoad(getMcpTokens, []);
  const [name, setName] = useState("Claude Code");
  const [days, setDays] = useState("30");
  const [canWrite, setCanWrite] = useState(true);
  const [secret, setSecret] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);

  async function run(action: () => Promise<void>) {
    setActionError(null);
    try {
      await action();
    } catch (err) {
      setActionError(errorMessage(err));
    }
    reload();
  }

  function create(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    void run(async () => setSecret((await createMcpToken({ name, canWrite, expiresInDays: Number(days) })).token));
  }

  const active = data?.filter((t) => !t.revokedAtUtc && new Date(t.expiresAtUtc) > new Date());
  return (
    <Card title={tr("Tokeny ręczne", "Manual tokens")}>
      <p className="muted">{tr("Tylko dla programów bez logowania OAuth. Token daje dostęp do Twoich zadań, więc nie wklejaj go do rozmowy ani do repozytorium.", "Only for programs without OAuth sign-in. A token gives access to your tasks, so never paste it into a chat or a repository.")}</p>
      {secret && (
        <Alert tone="success">
          <p>{tr("Skopiuj teraz. Token nie pokaże się ponownie.", "Copy it now. The token will not be shown again.")}</p>
          <CopyBox text={secret} />
          <CopyBox text={`claude mcp add --transport http nevermind ${serverUrl} --header "Authorization: Bearer ${secret}"`} />
          <Button variant="ghost" onClick={() => setSecret(null)}>{tr("Ukryj", "Hide")}</Button>
        </Alert>
      )}
      {active ? active.map((t) => (
        <div key={t.id} className="plain-row">
          <span className="row__text">
            <span className="row__title">{t.name}</span>
            <span className="row__meta">
              {t.canWrite ? tr("odczyt i zapis", "read and write") : tr("tylko odczyt", "read only")}, {tr("do", "until")} {new Date(t.expiresAtUtc).toLocaleDateString(locale())}
            </span>
          </span>
          <Button variant="ghost" onClick={() => { if (window.confirm(tr(`Unieważnić token „${t.name}”?`, `Revoke the token “${t.name}”?`))) void run(() => revokeMcpToken(t.id)); }}>{tr("Unieważnij", "Revoke")}</Button>
        </div>
      )) : <LoadState error={error} reload={reload} />}
      <details className="howto">
        <summary>{tr("Utwórz token", "Create a token")}</summary>
        <form className="stack" onSubmit={create}>
          <div className="two">
            <Field label={tr("Nazwa", "Name")} value={name} maxLength={100} required onChange={(e) => setName(e.target.value)} />
            <Field label={tr("Ważność (dni)", "Valid for (days)")} type="number" min={1} max={90} required value={days} onChange={(e) => setDays(e.target.value)} />
          </div>
          <div className="plain-row">
            <span>{tr("Może zmieniać dane", "Can change data")}</span>
            <Switch label={tr("Może zmieniać dane", "Can change data")} checked={canWrite} onChange={setCanWrite} />
          </div>
          <Button type="submit" variant="secondary">{tr("Utwórz", "Create")}</Button>
        </form>
      </details>
      {actionError && <Alert tone="error">{actionError}</Alert>}
    </Card>
  );
}
