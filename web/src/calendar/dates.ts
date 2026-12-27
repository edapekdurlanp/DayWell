/**
 * Dates are strings (2026-12-29) and times of day are minutes since midnight. Both mean what the user's wall
 * clock shows, exactly like the API. Date objects would bring the time zone of the browser into it.
 */
export type IsoDate = string

/** For example 2026-12-29T14:00. */
export type LocalTime = string

/** Months are counted through the years, so the month after December is simply one more. */
export type Month = number

export const DAY = 24 * 60

export const MONTHS = [
  'Ocak', 'Şubat', 'Mart', 'Nisan', 'Mayıs', 'Haziran',
  'Temmuz', 'Ağustos', 'Eylül', 'Ekim', 'Kasım', 'Aralık',
] as const

/** Monday comes first, as on the calendar page. */
export const WEEKDAYS = ['Pazartesi', 'Salı', 'Çarşamba', 'Perşembe', 'Cuma', 'Cumartesi', 'Pazar'] as const
export const WEEKDAYS_SHORT = ['Pzt', 'Sal', 'Çar', 'Per', 'Cum', 'Cmt', 'Paz'] as const

const DAY_MS = 86_400_000
const pad = (value: number) => String(value).padStart(2, '0')
const toIso = (utc: number): IsoDate => new Date(utc).toISOString().slice(0, 10)

export const dateOf = (time: LocalTime): IsoDate => time.slice(0, 10)
export const dayOfMonth = (date: IsoDate) => Number(date.slice(8, 10))
export const addDays = (date: IsoDate, days: number): IsoDate => toIso(Date.parse(date) + days * DAY_MS)
export const daysBetween = (from: IsoDate, to: IsoDate) => Math.round((Date.parse(to) - Date.parse(from)) / DAY_MS)

/** 0 is Monday. */
export const weekday = (date: IsoDate) => (new Date(date).getUTCDay() + 6) % 7

export const monthOf = (date: IsoDate): Month => Number(date.slice(0, 4)) * 12 + Number(date.slice(5, 7)) - 1
export const yearOf = (month: Month) => Math.floor(month / 12)
export const monthName = (month: Month) => MONTHS[month % 12] as string
export const firstDay = (month: Month): IsoDate => `${yearOf(month)}-${pad((month % 12) + 1)}-01`
export const daysIn = (month: Month) => daysBetween(firstDay(month), firstDay(month + 1))
export const lastDay = (month: Month): IsoDate => addDays(firstDay(month + 1), -1)

/** The 31st becomes the last day of a month that is shorter. */
export const sameDayIn = (month: Month, date: IsoDate): IsoDate =>
  addDays(firstDay(month), Math.min(dayOfMonth(date), daysIn(month)) - 1)

/** "14:30" or "2026-12-29T14:30" to minutes since midnight. */
export const minutesOf = (time: string) => Number(time.slice(-5, -3)) * 60 + Number(time.slice(-2))

export function clock(minutes: number) {
  const inDay = ((minutes % DAY) + DAY) % DAY
  return `${pad(Math.floor(inDay / 60))}:${pad(inDay % 60)}`
}

/** Minutes may go past midnight: 25 * 60 is one o'clock on the next day. */
export const localTime = (date: IsoDate, minutes: number): LocalTime =>
  `${addDays(date, Math.floor(minutes / DAY))}T${clock(minutes)}`

/** Minutes from the start of a day to a time, negative if the time is before that day. */
export const minutesInto = (date: IsoDate, time: LocalTime) => daysBetween(date, dateOf(time)) * DAY + minutesOf(time)

export function duration(minutes: number) {
  const hours = Math.floor(minutes / 60)
  const rest = minutes % 60
  return [hours && `${hours} sa`, rest && `${rest} dk`].filter(Boolean).join(' ') || '0 dk'
}

export const shortDate = (date: IsoDate) => `${dayOfMonth(date)} ${monthName(monthOf(date))}`
export const longDate = (date: IsoDate) => `${shortDate(date)} ${WEEKDAYS[weekday(date)]}`

export function relativeDate(date: IsoDate, today: IsoDate) {
  const days = daysBetween(today, date)
  return days === 0 ? 'bugün' : days === 1 ? 'yarın' : days === -1 ? 'dün' : longDate(date)
}

export interface Now {
  date: IsoDate
  minutes: number
}

export function nowIn(timeZone: string, moment = new Date()): Now {
  // Swedish happens to write dates the ISO way.
  const text = new Intl.DateTimeFormat('sv-SE', { timeZone, dateStyle: 'short', timeStyle: 'short' }).format(moment)
  return { date: text.slice(0, 10), minutes: minutesOf(text) }
}

export const browserTimeZone = () => Intl.DateTimeFormat().resolvedOptions().timeZone
