import { useState } from "react";
import { Button } from "../../components/ui/Button";
import { Chips } from "../../components/ui/controls";
import { tr } from "../../i18n";
import { alertText } from "./format";

const PRESETS = [10080, 4320, 1440, 60, 0, -1440, -2880];

/** When and how many times to notify. An empty list means no notification. */
export function AlertPicker({ value, onChange }: { value: number[]; onChange: (alerts: number[]) => void }) {
  const [custom, setCustom] = useState(false);
  const [amount, setAmount] = useState("2");
  const [unit, setUnit] = useState(1440);
  const [direction, setDirection] = useState(1);
  const minutes = Math.round(Number(amount)) * unit * direction;
  const valid = Number(amount) >= 1 && minutes <= 365 * 1440 && minutes >= -30 * 1440;

  const options: { id: number | "none"; label: string }[] = [
    ...[...new Set([...PRESETS, ...value])].sort((a, b) => b - a).map((id) => ({ id, label: alertText(id) })),
    { id: "none", label: tr("Bez powiadomienia", "No notification") },
  ];

  function toggle(id: number | "none") {
    if (id === "none") onChange([]);
    else onChange(value.includes(id) ? value.filter((v) => v !== id) : [...value, id]);
  }

  return (
    <fieldset className="group">
      <legend>{tr("Kiedy powiadomić", "When to notify")}</legend>
      <Chips label={tr("Kiedy powiadomić", "When to notify")} options={options} selected={value.length > 0 ? value : ["none"]} onSelect={toggle} />
      {custom ? (
        <div className="two two--always">
          <input className="field__input" type="number" min={1} max={365} inputMode="numeric" aria-label={tr("Ile", "How many")} value={amount} onChange={(e) => setAmount(e.target.value)} />
          <select className="field__input" aria-label={tr("Jednostka", "Unit")} value={unit} onChange={(e) => setUnit(Number(e.target.value))}>
            <option value={1}>{tr("minut", "minutes")}</option>
            <option value={60}>{tr("godzin", "hours")}</option>
            <option value={1440}>{tr("dni", "days")}</option>
          </select>
          <select className="field__input" aria-label={tr("Przed czy po terminie", "Before or after")} value={direction} onChange={(e) => setDirection(Number(e.target.value))}>
            <option value={1}>{tr("wcześniej", "before")}</option>
            <option value={-1}>{tr("po terminie", "after")}</option>
          </select>
          <Button variant="secondary" disabled={!valid} onClick={() => { if (!value.includes(minutes)) onChange([...value, minutes]); setCustom(false); }}>{tr("Dodaj", "Add")}</Button>
        </div>
      ) : (
        <button type="button" className="link-btn" onClick={() => setCustom(true)}>+ {tr("Inny czas", "Another time")}</button>
      )}
      <p className="field__hint">
        {value.length > 0
          ? tr("Gdy oznaczysz termin jako wykonany, kolejne powiadomienia o nim nie przyjdą.", "Once you mark a date as done, no more notifications about it will come.")
          : tr("Telefon nie powiadomi. Przypomnienie będzie tylko na liście.", "The phone will not notify you. The reminder is only on the list.")}
      </p>
    </fieldset>
  );
}
