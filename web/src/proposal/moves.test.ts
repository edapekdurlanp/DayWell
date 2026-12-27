import { describe, expect, it } from 'vitest'
import type { Move, Proposal } from '../api/types.ts'
import { concerns, describeMove, mainDay } from './moves.ts'

const move = (from: string | null, to: string | null): Move => ({ taskId: '1', title: 'Rapor', minutes: 60, from, to })
const proposal = (...moves: Move[]): Proposal => ({ id: '1', status: 'open', moves, blocks: [] })
const TODAY = '2026-12-28'
const SHOWN = '2026-12-29'

describe('moves', () => {
  it('names the date only if it is another day', () => {
    expect(describeMove(move('2026-12-29T14:00', '2026-12-29T18:00'), SHOWN, TODAY)).toBe('14:00 → 18:00')
    expect(describeMove(move('2026-12-29T14:00', '2026-12-28T09:00'), SHOWN, TODAY)).toBe('14:00 → bugün 09:00')
    expect(describeMove(move('2026-12-29T14:00', '2027-01-02T09:00'), SHOWN, TODAY)).toBe('14:00 → 2 Ocak 09:00')
    expect(describeMove(move('2026-12-29T14:00', null), '2026-12-30', TODAY)).toBe('yarın 14:00 → yer yok')
    expect(describeMove(move(null, '2026-12-29T09:00'), SHOWN, TODAY)).toBe('yeni → 09:00')
  })

  it('knows which days a proposal touches', () => {
    const both = proposal(move(null, '2027-01-02T09:00'), move('2026-12-29T14:00', '2026-12-30T09:00'))
    expect(['2026-12-29', '2026-12-30', '2026-12-31', '2027-01-02'].map((date) => concerns(both, date))).toEqual([true, true, false, true])
    expect(mainDay(both)).toBe('2026-12-29')
    expect(mainDay(proposal(move(null, '2027-01-02T09:00')))).toBe('2027-01-02')
  })
})
