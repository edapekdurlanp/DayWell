import { useState } from 'react'
import { useChange } from '../api/queries.ts'
import type { IsoDate } from '../calendar/dates.ts'
import { ConfirmButton, Form } from '../ui/form.tsx'
import { EventFields } from './EventFields.tsx'
import type { EventDraft } from './eventDraft.ts'

interface Props {
  initial: EventDraft
  submit: string
  save(draft: EventDraft): Promise<unknown>
  remove?: { label: string; run(): Promise<unknown> }
  isOccurrence?: boolean
  reminderHint: string | null
  /** Called with the day to look at next. */
  onDone(date: IsoDate): void
}

export function EventForm({ initial, submit, save, remove, isOccurrence, reminderHint, onDone }: Props) {
  const [draft, setDraft] = useState(initial)
  const change = useChange((run: () => Promise<unknown>) => run(), { showsErrors: true, onDone: () => onDone(draft.date) })

  return (
    <Form
      submit={submit}
      isBusy={change.isPending}
      error={change.error}
      onSubmit={() => change.mutate(() => save(draft))}
      actions={remove && (
        <ConfirmButton label={remove.label} question="Silinsin mi?" onConfirm={() => change.mutate(remove.run)} />
      )}
    >
      <EventFields draft={draft} onChange={setDraft} isOccurrence={isOccurrence} reminderHint={reminderHint} />
    </Form>
  )
}
