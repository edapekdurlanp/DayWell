import type { Frequency } from '../api/types.ts'
import { duration, weekday } from '../calendar/dates.ts'
import { Field, WeekdayPicker } from '../ui/form.tsx'
import { endsNextDay, weekdaysOf, withDate, withStart, type EventDraft } from './eventDraft.ts'

interface Props {
  draft: EventDraft
  onChange(draft: EventDraft): void
  /** One occurrence of a series has only a title and a time of its own. */
  isOccurrence?: boolean
  /** Says when reminders arrive. Null if this server cannot send any. */
  reminderHint: string | null
}

const FREQUENCIES: [Frequency | 'once', string][] = [
  ['once', 'Tekrarlanmaz'], ['daily', 'Her gün'], ['weekly', 'Her hafta'], ['monthly', 'Her ay'], ['yearly', 'Her yıl'],
]
const UNITS: Record<Frequency, string> = { daily: 'günde bir', weekly: 'haftada bir', monthly: 'ayda bir', yearly: 'yılda bir' }
const REMINDERS = [5, 10, 15, 30, 60, 120, 180, 1440, 2880, 10080]

export function EventFields({ draft, onChange, isOccurrence = false, reminderHint }: Props) {
  const change = (changes: Partial<EventDraft>) => onChange({ ...draft, ...changes })
  const reminders = [...new Set([...REMINDERS, ...(draft.reminderMinutes ? [draft.reminderMinutes] : [])])].toSorted((a, b) => a - b)

  return (
    <>
      <Field label="Başlık">
        <input data-start required maxLength={120} value={draft.title} onChange={(e) => change({ title: e.target.value })} />
      </Field>

      <Field label={draft.frequency === 'once' ? 'Gün' : 'İlk gün'}>
        <input type="date" required value={draft.date} onChange={(e) => e.target.value && onChange(withDate(draft, e.target.value))} />
      </Field>

      <div className="form-row">
        <Field label="Başlangıç">
          <input type="time" required value={draft.start} onChange={(e) => onChange(withStart(draft, e.target.value))} />
        </Field>
        <Field label="Bitiş" hint={draft.end && draft.start && endsNextDay(draft) ? 'Ertesi gün biter.' : undefined}>
          <input type="time" required value={draft.end} onChange={(e) => change({ end: e.target.value })} />
        </Field>
      </div>

      {!isOccurrence && (
        <>
          <Field label="Tekrar">
            <select value={draft.frequency} onChange={(e) => change({ frequency: e.target.value as EventDraft['frequency'] })}>
              {FREQUENCIES.map(([value, label]) => <option key={value} value={value}>{label}</option>)}
            </select>
          </Field>

          {draft.frequency !== 'once' && (
            <div className="form-row">
              <Field label={`Sıklık (kaç ${UNITS[draft.frequency]})`}>
                <input
                  type="number" required min={1} max={30} value={draft.interval || ''}
                  onChange={(e) => change({ interval: e.target.valueAsNumber || 0 })}
                />
              </Field>
              <Field label="Son gün" hint="Boşsa hep sürer.">
                <input type="date" min={draft.date} value={draft.until} onChange={(e) => change({ until: e.target.value })} />
              </Field>
            </div>
          )}

          {draft.frequency === 'weekly' && (
            <WeekdayPicker
              legend="Haftanın günleri"
              value={weekdaysOf(draft)}
              fixed={weekday(draft.date) + 1}
              onChange={(weekdays) => change({ weekdays })}
            />
          )}

          {reminderHint !== null && (
            <Field label="Hatırlatma" hint={draft.reminderMinutes ? reminderHint : undefined}>
              <select
                value={draft.reminderMinutes ?? ''}
                onChange={(e) => change({ reminderMinutes: Number(e.target.value) || null })}
              >
                <option value="">Yok</option>
                {reminders.map((minutes) => <option key={minutes} value={minutes}>{describeReminder(minutes)}</option>)}
              </select>
            </Field>
          )}
        </>
      )}
    </>
  )
}

const describeReminder = (minutes: number) =>
  `${minutes % 1440 === 0 ? `${minutes / 1440} gün` : duration(minutes)} önce`
