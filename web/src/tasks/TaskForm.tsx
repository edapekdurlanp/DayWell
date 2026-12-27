import { useState } from 'react'
import { useChange } from '../api/queries.ts'
import type { Priority, TaskDetails } from '../api/types.ts'
import { addDays, type IsoDate } from '../calendar/dates.ts'
import { Choice, ConfirmButton, Field, Form } from '../ui/form.tsx'

interface Props<Saved> {
  initial: TaskDetails
  today: IsoDate
  submit: string
  save(task: TaskDetails): Promise<Saved>
  remove?(): Promise<void>
  onSaved(saved: Saved): void
  onRemoved?(): void
}

const SHORTEST = 15
const LONGEST = 40 * 60
const PRIORITIES: [Priority, string][] = [['low', 'Düşük'], ['normal', 'Normal'], ['high', 'Yüksek']]

export function TaskForm<Saved>({ initial, today, submit, save, remove, onSaved, onRemoved }: Props<Saved>) {
  const [draft, setDraft] = useState(initial)
  const saving = useChange(save, { showsErrors: true, onDone: onSaved })
  const removing = useChange(remove ?? (() => Promise.resolve()), { showsErrors: true, onDone: onRemoved })

  const change = (changes: Partial<TaskDetails>) => setDraft({ ...draft, ...changes })
  const setMinutes = (minutes: number) => change({ minutes: Math.min(LONGEST, Math.max(SHORTEST, minutes)) })
  const rest = draft.minutes % 60

  return (
    <Form
      submit={submit}
      isBusy={saving.isPending || removing.isPending}
      error={saving.error ?? removing.error}
      onSubmit={() => saving.mutate({ ...draft, title: draft.title.trim() })}
      actions={remove && (
        <ConfirmButton label="Sil" question="Silinsin mi?" onConfirm={() => removing.mutate()} />
      )}
    >
      <Field label="Ne yapacaksın?">
        <input data-start required maxLength={120} value={draft.title} onChange={(e) => change({ title: e.target.value })} />
      </Field>

      <div className="form-row">
        <Field label="Süre (saat)">
          <select value={draft.minutes - rest} onChange={(e) => setMinutes(Number(e.target.value) + rest)}>
            {Array.from({ length: LONGEST / 60 + 1 }, (_, hours) => <option key={hours} value={hours * 60}>{hours}</option>)}
          </select>
        </Field>
        <Field label="Dakika">
          <select value={rest} onChange={(e) => setMinutes(draft.minutes - rest + Number(e.target.value))}>
            {[0, 15, 30, 45].map((minutes) => <option key={minutes} value={minutes}>{minutes}</option>)}
          </select>
        </Field>
      </div>

      <Field label="Son gün" hint="İş, en geç bu gün bitecek şekilde boş saatlerine yerleşir.">
        <input
          type="date" required min={today} max={addDays(today, 365)}
          value={draft.deadline} onChange={(e) => change({ deadline: e.target.value })}
        />
      </Field>

      <Choice legend="Öncelik" options={PRIORITIES} value={draft.priority} onChange={(priority) => change({ priority })} />
    </Form>
  )
}
