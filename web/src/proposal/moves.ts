import type { Move, Proposal } from '../api/types.ts'
import { dateOf, daysBetween, shortDate, type IsoDate, type LocalTime } from '../calendar/dates.ts'

/** Whether the proposal takes something away from this day or brings something to it. */
export const concerns = (proposal: Proposal, date: IsoDate) =>
  proposal.moves.some(({ from, to }) => [from, to].some((time) => time !== null && dateOf(time) === date))

/** The day to look at first: where something is taken away, or else where something new appears. */
export function mainDay({ moves }: Proposal): IsoDate | undefined {
  const time = moves.find((move) => move.from)?.from ?? moves.find((move) => move.to)?.to
  return time ? dateOf(time) : undefined
}

/** For example "14:00 → yarın 09:00". Times on the day that is shown need no date. */
export function describeMove({ from, to }: Move, shown: IsoDate, today: IsoDate) {
  return `${from ? timeOn(from, shown, today) : 'yeni'} → ${to ? timeOn(to, shown, today) : 'yer yok'}`
}

function timeOn(time: LocalTime, shown: IsoDate, today: IsoDate) {
  const date = dateOf(time)
  const clock = time.slice(11)

  if (date === shown) {
    return clock
  }

  const days = daysBetween(today, date)
  return `${days === 0 ? 'bugün' : days === 1 ? 'yarın' : shortDate(date)} ${clock}`
}
