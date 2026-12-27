import { describe, expect, it } from 'vitest'
import {
  addDays, clock, dateOf, daysIn, duration, firstDay, lastDay, localTime, longDate, minutesInto, minutesOf, monthName,
  monthOf, nowIn, relativeDate, sameDayIn, weekday, yearOf,
} from './dates.ts'
import { holidayOn } from './holidays.ts'

describe('dates', () => {
  it('counts over the ends of months and years', () => {
    expect(addDays('2026-12-31', 1)).toBe('2027-01-01')
    expect(addDays('2028-03-01', -1)).toBe('2028-02-29')
    expect(weekday('2026-12-29')).toBe(1)
  })

  it('does not lose a day when the clocks change', () => {
    expect(addDays('2027-03-27', 2)).toBe('2027-03-29')
    expect(addDays('2027-10-30', 2)).toBe('2027-11-01')
  })

  it('counts months through the years', () => {
    const december = monthOf('2026-12-29')
    expect(firstDay(december + 1)).toBe('2027-01-01')
    expect(lastDay(december + 2)).toBe('2027-02-28')
    expect([yearOf(december + 1), monthName(december + 1), daysIn(december + 1)]).toEqual([2027, 'Ocak', 31])
  })

  it('finds the same day in another month, or the last one if there is none', () => {
    const february = monthOf('2027-02-01')
    expect(sameDayIn(february, '2027-01-15')).toBe('2027-02-15')
    expect(sameDayIn(february, '2027-01-31')).toBe('2027-02-28')
    expect(sameDayIn(february - 2, '2027-01-31')).toBe('2026-12-31')
  })

  it('goes past midnight in both directions', () => {
    expect(localTime('2026-12-31', 25 * 60)).toBe('2027-01-01T01:00')
    expect(localTime('2027-01-01', -30)).toBe('2026-12-31T23:30')
    expect(minutesInto('2027-01-01', '2026-12-31T23:30')).toBe(-30)
    expect(minutesInto('2026-12-31', '2027-01-01T01:00')).toBe(25 * 60)
    expect(dateOf('2027-01-01T01:00')).toBe('2027-01-01')
  })

  it('reads and writes times', () => {
    expect([minutesOf('09:05'), minutesOf('2026-12-29T14:30')]).toEqual([545, 870])
    expect([clock(545), clock(24 * 60)]).toEqual(['09:05', '00:00'])
    expect([duration(45), duration(60), duration(150), duration(0)]).toEqual(['45 dk', '1 sa', '2 sa 30 dk', '0 dk'])
  })

  it('names days', () => {
    expect(longDate('2026-12-29')).toBe('29 Aralık Salı')
    expect(relativeDate('2027-01-01', '2026-12-31')).toBe('yarın')
    expect(relativeDate('2026-12-30', '2026-12-31')).toBe('dün')
    expect(relativeDate('2027-01-02', '2026-12-31')).toBe('2 Ocak Cumartesi')
  })

  it('knows what the clock shows elsewhere', () => {
    const moment = new Date('2026-12-31T22:30:00Z')
    expect(nowIn('Europe/Istanbul', moment)).toEqual({ date: '2027-01-01', minutes: 90 })
    expect(nowIn('America/New_York', moment)).toEqual({ date: '2026-12-31', minutes: 17 * 60 + 30 })
  })
})

describe('holidays', () => {
  it('knows fixed and moving holidays', () => {
    expect(holidayOn('2027-01-01')).toBe('Yılbaşı')
    expect(holidayOn('2027-03-08')).toBeUndefined()
    expect(['2027-03-09', '2027-03-10', '2027-03-11', '2027-03-12'].map(holidayOn)).toEqual([
      'Ramazan Bayramı', 'Ramazan Bayramı', 'Ramazan Bayramı', undefined,
    ])
    expect(holidayOn('2027-05-18')).toBe('Kurban Bayramı')
  })

  it('prefers the fixed name when two holidays meet', () => {
    expect(holidayOn('2027-05-19')).toBe('Gençlik Bayramı')
  })
})
