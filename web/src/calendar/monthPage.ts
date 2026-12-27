import type { CalendarData } from '../api/types.ts'
import { DAY, addDays, clock, dateOf, daysIn, duration, firstDay, minutesInto, type IsoDate, type Month } from './dates.ts'
import { holidayOn } from './holidays.ts'

/** What is printed on the page of one month. */
export interface MonthPage {
  month: Month
  days: PageDay[]
}

export interface PageDay {
  date: IsoDate
  isHoliday: boolean
  /** At most two lines fit into a day. */
  lines: PageLine[]
  /** How many more there are. */
  more: number
  /** All entries of the day, for pages that are too small for text. */
  marks: PageLine['kind'][]
}

export interface PageLine {
  kind: 'holiday' | 'event' | 'task' | 'done'
  text: string
}

const LINES = 2

export function monthPage(month: Month, data?: CalendarData): MonthPage {
  return { month, days: Array.from({ length: daysIn(month) }, (_, day) => pageDay(addDays(firstDay(month), day), data)) }
}

function pageDay(date: IsoDate, data?: CalendarData): PageDay {
  const holiday = holidayOn(date)
  const holidays: PageLine[] = holiday ? [{ kind: 'holiday', text: holiday }] : []

  // An event that goes on after midnight is printed only on the day it starts.
  const events = (data?.events ?? [])
    .filter((event) => dateOf(event.start) === date)
    .map((event): PageLine => ({ kind: 'event', text: `${clock(minutesInto(date, event.start))} ${event.title}` }))

  const tasks = tasksOn(date, data)
  const all = [...holidays, ...events, ...tasks]

  // If a day has events as well as tasks, show one of each.
  const mixed = [...holidays, ...events.slice(0, 1), ...tasks.slice(0, 1)]
  const lines = (mixed.length >= LINES ? mixed : all).slice(0, LINES)

  return {
    date,
    isHoliday: holiday !== undefined,
    lines,
    more: all.length - lines.length,
    marks: [...events, ...tasks].map((line) => line.kind),
  }
}

/** One line for each task, however many blocks it has on that day. */
function tasksOn(date: IsoDate, data?: CalendarData): PageLine[] {
  const tasks = new Map<string, { title: string; minutes: number; isDone: boolean }>()

  for (const block of data?.blocks ?? []) {
    const start = Math.max(0, minutesInto(date, block.start))
    const end = Math.min(DAY, minutesInto(date, block.end))

    if (end > start) {
      const task = tasks.get(block.taskId) ?? { title: block.title, minutes: 0, isDone: block.isTaskCompleted }
      tasks.set(block.taskId, { ...task, minutes: task.minutes + end - start })
    }
  }

  return [...tasks.values()].map((task) => ({
    kind: task.isDone ? 'done' : 'task',
    text: `${task.title} · ${duration(task.minutes)}`,
  }))
}
