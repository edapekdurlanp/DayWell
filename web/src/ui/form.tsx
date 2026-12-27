import { useState, type ReactNode } from 'react'
import { messageOf } from '../api/client.ts'
import { WEEKDAYS, WEEKDAYS_SHORT } from '../calendar/dates.ts'
import './form.css'

/** A label around its control, so a click on the text works too. */
export function Field({ label, hint, children }: { label: string; hint?: string; children: ReactNode }) {
  return (
    <label className="field">
      <span>{label}</span>
      {children}
      {hint && <small>{hint}</small>}
    </label>
  )
}

interface ChoiceProps<Value extends string> {
  legend: string
  options: [value: Value, label: string][]
  value: Value
  onChange(value: Value): void
}

/** A few options next to each other, of which one is chosen. */
export function Choice<Value extends string>({ legend, options, value, onChange }: ChoiceProps<Value>) {
  return (
    <fieldset className="choice">
      <legend>{legend}</legend>
      <div>
        {options.map(([option, label]) => (
          <label key={option}>
            <input type="radio" name={legend} checked={option === value} onChange={() => onChange(option)} />
            {label}
          </label>
        ))}
      </div>
    </fieldset>
  )
}

interface WeekdaysProps {
  legend: string
  /** 1 is Monday. */
  value: number[]
  /** A day that cannot be turned off. */
  fixed?: number
  onChange(value: number[]): void
}

export function WeekdayPicker({ legend, value, fixed, onChange }: WeekdaysProps) {
  const toggle = (day: number) =>
    onChange(value.includes(day) ? value.filter((other) => other !== day) : [...value, day].toSorted((a, b) => a - b))

  return (
    <fieldset className="choice">
      <legend>{legend}</legend>
      <div>
        {WEEKDAYS_SHORT.map((name, i) => (
          <label key={name}>
            <input
              type="checkbox"
              aria-label={WEEKDAYS[i]}
              checked={value.includes(i + 1)}
              disabled={fixed === i + 1}
              onChange={() => toggle(i + 1)}
            />
            {name}
          </label>
        ))}
      </div>
    </fieldset>
  )
}

interface FormProps {
  submit: string
  isBusy: boolean
  error: unknown
  onSubmit(): void
  children: ReactNode
  /** Shown next to the submit button. */
  actions?: ReactNode
}

export function Form({ submit, isBusy, error, onSubmit, children, actions }: FormProps) {
  return (
    <form
      className="form"
      onSubmit={(event) => {
        event.preventDefault()
        onSubmit()
      }}
    >
      {children}
      {error ? <p className="form-error" role="alert">{messageOf(error)}</p> : null}
      <div className="form-actions">
        <button type="submit" className="button is-primary" disabled={isBusy}>{submit}</button>
        {actions}
      </div>
    </form>
  )
}

/** Asks once more before something that cannot be undone. */
export function ConfirmButton({ label, question, onConfirm }: { label: string; question: string; onConfirm(): void }) {
  const [isAsking, setAsking] = useState(false)

  return (
    <button
      type="button"
      className="button is-danger"
      onClick={() => (isAsking ? onConfirm() : setAsking(true))}
      onBlur={() => setAsking(false)}
    >
      {isAsking ? question : label}
    </button>
  )
}
