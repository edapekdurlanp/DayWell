import { describe, expect, it } from 'vitest'
import { draftOf, endsNextDay, newEventDraft, toEvent, withDate, withStart, type EventDraft } from './eventDraft.ts'

const TUESDAY = '2026-12-29'
const draft = (changes: Partial<EventDraft> = {}): EventDraft => ({ ...newEventDraft(TUESDAY, 14 * 60), title: 'Toplantı', ...changes })

describe('event draft', () => {
  it('becomes an event that happens once', () => {
    expect(toEvent(draft({ title: ' Toplantı ' }))).toEqual({
      title: 'Toplantı', start: '2026-12-29T14:00', end: '2026-12-29T15:00', repeat: null, reminderMinutes: null,
    })
  })

  it('ends on the next day if the end is not after the start', () => {
    expect(toEvent(draft({ start: '22:00', end: '01:30' })).end).toBe('2026-12-30T01:30')
    expect(toEvent(draft({ start: '22:00', end: '22:00' })).end).toBe('2026-12-30T22:00')
    expect([endsNextDay(draft({ end: '00:00' })), endsNextDay(draft())]).toEqual([true, false])
  })

  it('keeps its length when the start changes', () => {
    const evening = withStart(draft({ end: '15:30' }), '23:00')
    expect([evening.start, evening.end]).toEqual(['23:00', '00:30'])
    // While the field is being cleared there is no start to go by.
    expect(withStart(draft(), '').end).toBe('15:00')
  })

  it('always repeats on the weekday it starts on', () => {
    const weekly = draft({ frequency: 'weekly', weekdays: [5] })
    expect(toEvent(weekly).repeat).toEqual({ frequency: 'weekly', interval: 1, weekdays: [2, 5], until: null })
    expect(toEvent(draft({ frequency: 'monthly', weekdays: [5] })).repeat?.weekdays).toBeNull()
  })

  it('takes the weekday along to another date only if it is the only one', () => {
    const friday = '2027-01-01'
    expect(toEvent(withDate(draft({ frequency: 'weekly' }), friday)).repeat?.weekdays).toEqual([5])
    expect(toEvent(withDate(draft({ frequency: 'weekly', weekdays: [4] }), friday)).repeat?.weekdays).toEqual([2, 4, 5])
  })

  it('survives the way to the form and back', () => {
    const event = {
      title: 'Ders', start: '2026-12-29T23:00', end: '2026-12-30T01:00',
      repeat: { frequency: 'weekly' as const, interval: 2, weekdays: [2, 4], until: '2027-06-01' }, reminderMinutes: 60,
    }
    expect(toEvent(draftOf(event))).toEqual(event)
  })
})
