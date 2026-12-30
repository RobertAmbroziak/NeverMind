import { useState } from "react";
import { useNavigate } from "react-router-dom";
import { PageHeader } from "../../components/layout/PageHeader";
import { Alert } from "../../components/ui/Alert";
import { Button } from "../../components/ui/Button";
import { LoadState } from "../../components/ui/controls";
import { Field } from "../../components/ui/Field";
import { tr } from "../../i18n";
import { shortTime } from "../../lib/dates";
import { errorMessage } from "../../lib/errors";
import { useLoad } from "../../lib/useLoad";
import { AlertPicker } from "./AlertPicker";
import { remindersApi, type ReminderSettings } from "./api";

export function DefaultsPage() {
  const { data, error, reload } = useLoad(remindersApi.settings, []);
  return (
    <div className="page">
      <PageHeader title={tr("Domyślne przypomnienia", "Default reminders")} back="/ustawienia" />
      <p className="muted">{tr("Te wartości dostaje każde nowe przypomnienie. Istniejących nie zmieniają.", "Every new reminder starts with these values. Existing ones do not change.")}</p>
      {data ? <DefaultsForm initial={data} /> : <LoadState error={error} reload={reload} />}
    </div>
  );
}

function DefaultsForm({ initial }: { initial: ReminderSettings }) {
  const navigate = useNavigate();
  const [time, setTime] = useState(shortTime(initial.defaultTime));
  const [alerts, setAlerts] = useState(initial.defaultAlerts);
  const [error, setError] = useState<string | null>(null);

  async function save() {
    try {
      await remindersApi.saveSettings({ defaultTime: `${time}:00`, defaultAlerts: alerts });
      navigate("/ustawienia");
    } catch (err) {
      setError(errorMessage(err));
    }
  }

  return (
    <div className="stack-lg">
      <Field label={tr("Godzina", "Time")} type="time" value={time} onChange={(e) => setTime(e.target.value)} />
      <AlertPicker value={alerts} onChange={setAlerts} />
      {error && <Alert tone="error">{error}</Alert>}
      <Button block disabled={!time} onClick={() => void save()}>{tr("Zapisz", "Save")}</Button>
    </div>
  );
}
