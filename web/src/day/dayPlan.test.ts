import { describe, expect, it } from 'vitest'
import type { Block, CalendarData, Occurrence, Proposal, Settings } from '../api/types.ts'
import { clock } from '../calendar/dates.ts'
import { dayPlan, visibleHours, type DayItem } from './dayPlan.ts'

const DATE = '2026-12-29'
const event = (title: string, start: string, end: string, date = DATE): Occurrence => ({
  eventId: title, date, title, start: `${date}T${start}`, end: end.includes('T') ? end : `${date}T${end}`, repeats: false, isChanged: false,
})
const block = (title: string, start: string, end: string, isTaskCompleted = false): Block => ({
  id: `${title} ${start}`, taskId: title, title, start: `${DATE}T${start}`, end: `${DATE}T${end}`, isPinned: false, isTaskCompleted,
})
const settings: Settings = {
  timeZone: 'Europe/Istanbul', dayStart: '09:00', dayEnd: '22:00', breakStart: '12:00', breakEnd: '13:00', planDays: [1, 2, 3, 4, 5, 6, 7],
}

/** For example "Rapor 14:00-15:00 conflict 1/2". */
const describeItem = (item: DayItem) =>
  [
    item.title,
    `${clock(item.start)}-${clock(item.end)}`,
    item.isProposed && 'proposed',
    item.isInConflict && 'conflict',
    item.columns > 1 && `${item.column + 1}/${item.columns}`,
  ].filter(Boolean).join(' ')

const day: CalendarData = {
  events: [event('Ders', '09:00', '12:00'), event('Toplantı', '14:00', '15:00')],
  blocks: [block('Rapor', '13:00', '15:00'), block('Spor', '17:00', '18:00')],
}
const proposal: Proposal = {
  id: '1',
  status: 'open',
  moves: [{ taskId: 'Rapor', title: 'Rapor', minutes: 60, from: `${DATE}T14:00`, to: `${DATE}T18:00` }],
  blocks: [block('Rapor', '13:00', '14:00'), block('Rapor', '18:00', '19:00'), block('Spor', '17:00', '18:00')],
}

describe('day plan', () => {
  it('shows a proposal as if it were accepted and marks the new places', () => {
    const items = dayPlan(DATE, day, proposal)

    expect(items.map(describeItem)).toEqual([
      'Ders 09:00-12:00',
      'Rapor 13:00-14:00 proposed',
      'Toplantı 14:00-15:00',
      'Spor 17:00-18:00',
      'Rapor 18:00-19:00 proposed',
    ])
    // Only what really exists can be dragged or opened.
    expect(items.filter((item) => item.block).map((item) => item.title)).toEqual(['Spor'])
  })

  it('shows the conflict side by side once the proposal is declined', () => {
    expect(dayPlan(DATE, day, { ...proposal, status: 'declined' }).map(describeItem)).toEqual([
      'Ders 09:00-12:00',
      'Rapor 13:00-15:00 conflict 1/2',
      'Toplantı 14:00-15:00 2/2',
      'Spor 17:00-18:00',
    ])
  })

  it('keeps the key of a block that moves, so that it can glide', () => {
    const keyAt = (items: DayItem[], time: string) => items.find((item) => clock(item.start) === time)?.key
    const moved = { ...proposal, blocks: [block('Rapor', '13:00', '15:00'), block('Spor', '19:00', '20:00'), block('Spor', '21:00', '22:00')] }
    const [before, shortened, after] = [dayPlan(DATE, day), dayPlan(DATE, day, proposal), dayPlan(DATE, day, moved)]

    expect(keyAt(shortened, '13:00')).toBe(keyAt(before, '13:00'))
    expect(keyAt(after, '19:00')).toBe(keyAt(before, '17:00'))
    // Only one of the new places can be the old block.
    expect(keyAt(after, '21:00')).not.toBe(keyAt(before, '17:00'))
    expect(new Set(shortened.map((item) => item.key)).size).toBe(shortened.length)
  })

  it('keeps finished tasks in the preview and never calls them a conflict', () => {
    const data = { ...day, blocks: [...day.blocks, block('Bitti', '14:00', '15:00', true)] }

    expect(dayPlan(DATE, data, proposal).map(describeItem)).toContain('Bitti 14:00-15:00 2/2')
    expect(dayPlan(DATE, { events: [], blocks: [block('Bitti', '14:00', '15:00', true)] }).map(describeItem)).toEqual(['Bitti 14:00-15:00'])
  })

  it('cuts an event across midnight into its two days', () => {
    const night = { events: [event('Gece treni', '22:00', '2026-12-30T07:00')], blocks: [] }

    expect(dayPlan(DATE, night).map(describeItem)).toEqual(['Gece treni 22:00-00:00'])
    expect(dayPlan('2026-12-30', night).map(describeItem)).toEqual(['Gece treni 00:00-07:00'])
    expect(dayPlan('2026-12-31', night)).toEqual([])
  })

  it('reuses columns in a long chain of overlaps', () => {
    const chain = {
      events: [event('A', '09:00', '11:00'), event('B', '10:00', '12:00'), event('C', '11:00', '13:00'), event('D', '13:00', '14:00')],
      blocks: [],
    }

    expect(dayPlan(DATE, chain).map(describeItem)).toEqual([
      'A 09:00-11:00 1/2', 'B 10:00-12:00 2/2', 'C 11:00-13:00 1/2', 'D 13:00-14:00',
    ])
  })
})

describe('visible hours', () => {
  it('covers the planning hours and whatever lies outside of them', () => {
    expect(visibleHours([], settings)).toEqual({ from: 540, to: 1320 })
    expect(visibleHours(dayPlan(DATE, { events: [event('Koşu', '06:45', '07:30'), event('Film', '21:00', '23:10')], blocks: [] }), settings))
      .toEqual({ from: 360, to: 1440 })
    expect(visibleHours([], { ...settings, dayEnd: '00:00' }).to).toBe(1440)
  })
})
