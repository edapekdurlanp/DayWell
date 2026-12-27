import { useState } from 'react'
import { send } from '../api/client.ts'
import { useEvent } from '../api/queries.ts'
import type { Occurrence } from '../api/types.ts'
import { dateOf, shortDate, type IsoDate } from '../calendar/dates.ts'
import { Choice } from '../ui/form.tsx'
import { Panel } from '../ui/Panel.tsx'
import type { Navigation } from '../navigation.ts'
import { EventForm } from './EventForm.tsx'
import { draftOf, newEventDraft, toEvent, toOccurrence } from './eventDraft.ts'

interface NewEventProps {
  date: IsoDate
  start: number
  reminderHint: string | null
  navigation: Navigation
}

export function NewEvent({ date, start, reminderHint, navigation }: NewEventProps) {
  return (
    <Panel title="Yeni etkinlik" leave="Vazgeç" onLeave={navigation.back}>
      <EventForm
        initial={newEventDraft(date, start)}
        submit="Ekle"
        save={(draft) => send('POST', '/events', toEvent(draft))}
        reminderHint={reminderHint}
        onDone={(day) => navigation.show({ name: 'day', date: day })}
      />
    </Panel>
  )
}

interface EditEventProps {
  occurrence: Occurrence
  reminderHint: string | null
  navigation: Navigation
}

/** Edits a single event, one day of a series or the whole series. */
export function EditEvent({ occurrence, reminderHint, navigation }: EditEventProps) {
  const [scope, setScope] = useState<'one' | 'all'>(occurrence.repeats ? 'one' : 'all')
  const event = useEvent(occurrence.eventId)
  const path = `/events/${occurrence.eventId}`
  const day = dateOf(occurrence.start)

  return (
    <Panel title={occurrence.title} leave="Geri" onLeave={navigation.back}>
      {occurrence.repeats && (
        <Choice
          legend="Hangisi değişsin?"
          options={[['one', `Yalnızca ${shortDate(day)}`], ['all', 'Bütün tekrarlar']]}
          value={scope}
          onChange={(value) => setScope(value)}
        />
      )}

      {scope === 'one' && (
        <EventForm
          initial={draftOf(occurrence)}
          submit="Kaydet"
          save={(draft) => send('PUT', `${path}/occurrences/${occurrence.date}`, toOccurrence(draft))}
          remove={{ label: 'Bu günü sil', run: () => send('DELETE', `${path}/occurrences/${occurrence.date}`) }}
          isOccurrence
          reminderHint={reminderHint}
          onDone={(date) => navigation.show({ name: 'day', date })}
        />
      )}

      {scope === 'all' && event.data && (
        <EventForm
          initial={draftOf(event.data)}
          submit="Kaydet"
          save={(draft) => send('PUT', path, toEvent(draft))}
          remove={{ label: occurrence.repeats ? 'Bütün tekrarları sil' : 'Sil', run: () => send('DELETE', path) }}
          reminderHint={reminderHint}
          // The series may have begun long ago, so stay on the day it was opened from.
          onDone={(date) => navigation.show({ name: 'day', date: occurrence.repeats ? day : date })}
        />
      )}
    </Panel>
  )
}
