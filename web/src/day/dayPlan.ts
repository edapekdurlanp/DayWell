import type { Block, CalendarData, Occurrence, Proposal, ProposedBlock, Settings } from '../api/types.ts'
import { DAY, minutesInto, minutesOf, type IsoDate, type LocalTime } from '../calendar/dates.ts'

/** One rectangle on the timeline of a day. */
export interface DayItem {
  /** Stays the same while a block moves, so the rectangle glides to its new place. */
  key: string
  title: string
  /** Minutes since midnight, cut off where the day begins and ends. */
  start: number
  end: number
  event?: Occurrence
  /** Missing for a place that is only proposed. */
  block?: Block
  isProposed: boolean
  isInConflict: boolean
  /** Items at the same time stand side by side. */
  column: number
  columns: number
}

type Source = Pick<DayItem, 'key' | 'event' | 'block'> & { place: { title: string; start: LocalTime; end: LocalTime } }

/**
 * Everything on one day. While a proposal waits for an answer, the day already looks the way it would be,
 * with the new places marked.
 */
export function dayPlan(date: IsoDate, data: CalendarData, proposal?: Proposal | null): DayItem[] {
  const events = data.events.map((event) => ({ key: `${event.eventId} ${event.date}`, place: event, event }))
  const blocks = proposal?.status === 'open'
    ? preview(data.blocks, proposal.blocks)
    : data.blocks.map((block) => ({ key: block.id, place: block, block }))

  const items = [...events, ...blocks].map((source) => toItem(date, source)).filter((item) => item.end > item.start)

  for (const item of items) {
    item.isInConflict = !item.event && !item.block?.isTaskCompleted && items.some((other) => other !== item && overlap(item, other))
  }

  return sideBySide(items)
}

/** The blocks as they would be, each with the key of the block it comes from. */
function preview(current: Block[], proposed: ProposedBlock[]): Source[] {
  const at = (place: ProposedBlock) => (block: Block) => block.taskId === place.taskId && block.start === place.start
  const completed = current.filter((block) => block.isTaskCompleted)
  const moving = current.filter((block) => !block.isTaskCompleted && !proposed.some((place) => at(place)(block)))

  return [
    ...completed.map((block) => ({ key: block.id, place: block, block })),
    ...proposed.map((place) => {
      const block = current.find(at(place))

      if (block) {
        return { key: block.id, place, block: block.end === place.end ? block : undefined }
      }

      const from = moving.find(({ taskId }) => taskId === place.taskId)
      moving.splice(0, moving.length, ...moving.filter((other) => other !== from))
      return { key: from?.id ?? `${place.taskId} ${place.start}`, place }
    }),
  ]
}

const toItem = (date: IsoDate, { key, place, event, block }: Source): DayItem => ({
  key,
  title: place.title,
  start: Math.max(0, minutesInto(date, place.start)),
  end: Math.min(DAY, minutesInto(date, place.end)),
  event,
  block,
  isProposed: !event && !block,
  isInConflict: false,
  column: 0,
  columns: 1,
})

const overlap = (a: DayItem, b: DayItem) => a.start < b.end && b.start < a.end

/** Puts items that overlap into columns. A group of overlapping items shares the same number of columns. */
function sideBySide(items: DayItem[]): DayItem[] {
  const sorted = items.toSorted((a, b) => a.start - b.start || b.end - a.end)
  let group: DayItem[] = []
  let groupEnd = 0

  const close = () => {
    const columns = Math.max(0, ...group.map((member) => member.column)) + 1
    group.forEach((member) => (member.columns = columns))
    group = []
  }

  for (const current of sorted) {
    if (current.start >= groupEnd) {
      close()
    }

    const taken = group.filter((member) => overlap(member, current)).map((member) => member.column)
    current.column = 0
    while (taken.includes(current.column)) {
      current.column++
    }

    group.push(current)
    groupEnd = Math.max(groupEnd, current.end)
  }

  close()
  return sorted
}

/** The hours to show: the planning hours, and more if something lies outside of them. */
export function visibleHours(items: DayItem[], settings: Settings): { from: number; to: number } {
  const from = Math.min(minutesOf(settings.dayStart), ...items.map((entry) => entry.start))
  const to = Math.max(minutesOf(settings.dayEnd) || DAY, ...items.map((entry) => entry.end))

  return { from: Math.floor(from / 60) * 60, to: Math.ceil(to / 60) * 60 }
}
