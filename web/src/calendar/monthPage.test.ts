import { describe, expect, it } from 'vitest'
import type { Block, CalendarData, Occurrence } from '../api/types.ts'
import { monthOf } from './dates.ts'
import { monthPage } from './monthPage.ts'

const event = (title: string, start: string, end: string): Occurrence => ({
  eventId: title, date: start.slice(0, 10), title, start, end, repeats: false, isChanged: false,
})
const block = (title: string, start: string, end: string, isTaskCompleted = false): Block => ({
  id: title + start, taskId: title, title, start, end, isPinned: false, isTaskCompleted,
})
const dayOf = (date: string, data: CalendarData) =>
  monthPage(monthOf(date), data).days.find((day) => day.date === date)

describe('month page', () => {
  it('adds up the blocks of a task and shows it next to an event', () => {
    const day = dayOf('2026-12-29', {
      events: [event('Ders', '2026-12-29T09:00', '2026-12-29T12:00'), event('Dişçi', '2026-12-29T15:00', '2026-12-29T16:00')],
      blocks: [block('Rapor', '2026-12-29T13:00', '2026-12-29T15:00'), block('Rapor', '2026-12-29T16:00', '2026-12-29T17:00')],
    })

    expect(day?.lines).toEqual([{ kind: 'event', text: '09:00 Ders' }, { kind: 'task', text: 'Rapor · 3 sa' }])
    expect(day?.more).toBe(1)
    expect(day?.marks).toEqual(['event', 'event', 'task'])
  })

  it('uses both lines for tasks when there are no events', () => {
    const day = dayOf('2026-12-29', {
      events: [],
      blocks: [block('Rapor', '2026-12-29T09:00', '2026-12-29T09:45'), block('Spor', '2026-12-29T17:00', '2026-12-29T18:00', true)],
    })

    expect(day?.lines).toEqual([{ kind: 'task', text: 'Rapor · 45 dk' }, { kind: 'done', text: 'Spor · 1 sa' }])
    expect(day?.more).toBe(0)
  })

  it('names the holiday first', () => {
    const day = dayOf('2027-01-01', { events: [event('Kahvaltı', '2027-01-01T10:00', '2027-01-01T11:00')], blocks: [] })

    expect(day?.isHoliday).toBe(true)
    expect(day?.lines.map((line) => line.text)).toEqual(['Yılbaşı', '10:00 Kahvaltı'])
  })

  it('prints a night event on the day it starts and splits a task at midnight', () => {
    const data = {
      events: [event('Gece treni', '2026-12-29T22:00', '2026-12-30T07:00')],
      blocks: [block('Nöbet', '2026-12-29T23:00', '2026-12-30T01:00')],
    }

    expect(dayOf('2026-12-29', data)?.lines.map((line) => line.text)).toEqual(['22:00 Gece treni', 'Nöbet · 1 sa'])
    expect(dayOf('2026-12-30', data)?.lines.map((line) => line.text)).toEqual(['Nöbet · 1 sa'])
  })

  it('has a day for every date even without data', () => {
    expect(monthPage(monthOf('2028-02-01')).days).toHaveLength(29)
  })
})
