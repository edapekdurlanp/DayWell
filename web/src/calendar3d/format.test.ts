import { describe, expect, it } from 'vitest'
import { monthOf } from '../calendar/dates.ts'
import { cellOf, cellsOf, rowsOf, TALL, targetAt, WIDE } from './format.ts'

const month = (date: string) => monthOf(date)

describe.each([WIDE, TALL])('$name page', (format) => {
  it('finds every day in its own cell', () => {
    for (const first of ['2026-12-01', '2027-02-01', '2027-05-01']) {
      for (const { date, isInMonth, box } of cellsOf(format, month(first))) {
        const target = targetAt(format, month(first), box.x + box.width / 2, box.y + box.height / 2)

        if (isInMonth) {
          expect(target).toEqual({ kind: 'day', date })
          expect(cellOf(format, date, month(first))).toEqual(box)
        }
      }
    }
  })

  it('turns at the bottom corners', () => {
    expect(targetAt(format, month('2026-12-01'), format.width - 60, format.height - 40)).toEqual({ kind: 'next' })
    expect(targetAt(format, month('2026-12-01'), 60, format.height - 40)).toEqual({ kind: 'previous' })
    expect(targetAt(format, month('2026-12-01'), format.art.width / 2, format.art.height / 2)).toEqual({ kind: 'page' })
  })

  it('has as many rows as the month needs', () => {
    expect(['2027-02-01', '2026-12-01', '2027-05-01'].map((date) => rowsOf(month(date)))).toEqual([4, 5, 6])
  })
})
