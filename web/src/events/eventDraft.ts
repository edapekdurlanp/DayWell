import type { EventDetails, Frequency, OccurrenceDetails } from '../api/types.ts'
import { clock, DAY, dateOf, localTime, minutesInto, minutesOf, weekday, type IsoDate, type Now } from '../calendar/dates.ts'

/** An event the way the form asks for it: one day and two times. */
export interface EventDraft {
  title: string
  date: IsoDate
  start: string
  /** At or before the start means on the next day. */
  end: string
  frequency: Frequency | 'once'
  interval: number
  /** 1 is Monday. */
  weekdays: number[]
  until: IsoDate | ''
  reminderMinutes: number | null
}

/** A new event begins at the next full hour, on other days than today at nine. */
export const suggestedStart = (date: IsoDate, now: Now) =>
  date === now.date ? Math.min(23, Math.floor(now.minutes / 60) + 1) * 60 : 9 * 60

export const newEventDraft = (date: IsoDate, start: number): EventDraft => ({
  title: '',
  date,
  start: clock(start),
  end: clock(start + 60),
  frequency: 'once',
  interval: 1,
  weekdays: [],
  until: '',
  reminderMinutes: null,
})

export const draftOf = (event: OccurrenceDetails & Partial<EventDetails>): EventDraft => ({
  title: event.title,
  date: dateOf(event.start),
  start: event.start.slice(11),
  end: event.end.slice(11),
  frequency: event.repeat?.frequency ?? 'once',
  interval: event.repeat?.interval ?? 1,
  weekdays: event.repeat?.weekdays ?? [],
  until: event.repeat?.until ?? '',
  reminderMinutes: event.reminderMinutes ?? null,
})

export const endsNextDay = (draft: EventDraft) => minutesOf(draft.end) <= minutesOf(draft.start)

/** Moves the end along with the start. */
export const withStart = (draft: EventDraft, start: string): EventDraft => ({
  ...draft,
  start,
  end: start ? clock(minutesOf(start) + length(draft)) : draft.end,
})

/** A weekly event always happens on the weekday it starts on. */
export const weekdaysOf = (draft: EventDraft) =>
  [...new Set([...draft.weekdays, weekday(draft.date) + 1])].toSorted((a, b) => a - b)

/** Moves the weekday along with the date, unless several weekdays were chosen. */
export const withDate = (draft: EventDraft, date: IsoDate): EventDraft => ({
  ...draft,
  date,
  weekdays: weekdaysOf(draft).length > 1 ? weekdaysOf(draft) : [],
})

export const toOccurrence = (draft: EventDraft): OccurrenceDetails => ({
  title: draft.title.trim(),
  start: `${draft.date}T${draft.start}`,
  end: localTime(draft.date, minutesOf(draft.start) + length(draft)),
})

export const toEvent = (draft: EventDraft): EventDetails => ({
  ...toOccurrence(draft),
  repeat: draft.frequency === 'once' ? null : {
    frequency: draft.frequency,
    interval: draft.interval,
    weekdays: draft.frequency === 'weekly' ? weekdaysOf(draft) : null,
    until: draft.until || null,
  },
  reminderMinutes: draft.reminderMinutes,
})

const length = (draft: EventDraft) => {
  const minutes = minutesInto(draft.date, `${draft.date}T${draft.end}`) - minutesOf(draft.start)
  return minutes > 0 ? minutes : minutes + DAY
}
