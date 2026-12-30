import { useState } from "react";
import { tr } from "../../i18n";
import { Field } from "./Field";

/** "1530" → "15:30", "9" → "09". Anything but digits is dropped, the colon appears by itself. */
function format(text: string): string {
  let digits = text.replace(/\D/g, "");
  if (/^[3-9]/.test(digits)) digits = `0${digits}`;
  digits = digits.slice(0, 4);
  return digits.length > 2 ? `${digits.slice(0, 2)}:${digits.slice(2)}` : digits;
}

/** "9" and "15" are enough for a full hour. */
function complete(text: string): string {
  return /^\d{1,2}$/.test(text) ? `${text.padStart(2, "0")}:00` : text;
}

const isTime = (text: string) => /^([01]\d|2[0-3]):[0-5]\d$/.test(text);

/** Hour typed on the numeric keyboard, without the clock of the phone. `onChange` gets "HH:mm", or "" while it is empty or wrong. */
export function TimeField({ label, value, onChange, required, disabled }: {
  label: string;
  value: string;
  onChange: (time: string) => void;
  required?: boolean;
  disabled?: boolean;
}) {
  const [text, setText] = useState(value);
  const [left, setLeft] = useState(false);
  const message = tr("Wpisz godzinę, np. 15:30.", "Enter a time, e.g. 15:30.");
  const wrong = text !== "" && !isTime(complete(text));

  function change(input: HTMLInputElement, next: string) {
    const time = complete(next);
    setText(next);
    // Stops the form from being saved with a wrong hour.
    input.setCustomValidity(next === "" || isTime(time) ? "" : message);
    onChange(isTime(time) ? time : "");
  }

  return (
    <Field
      label={label}
      type="text"
      inputMode="numeric"
      autoComplete="off"
      placeholder={tr("np. 15:30", "e.g. 15:30")}
      maxLength={5}
      required={required}
      disabled={disabled}
      value={text}
      error={left && wrong ? message : undefined}
      onFocus={(e) => { setLeft(false); e.target.select(); }}
      onChange={(e) => change(e.target, format(e.target.value))}
      onBlur={(e) => { setLeft(true); change(e.target, complete(text)); }}
    />
  );
}
