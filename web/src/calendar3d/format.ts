import { addDays, dayOfMonth, daysIn, firstDay, weekday, type IsoDate, type Month } from '../calendar/dates.ts'

export interface Box {
  x: number
  y: number
  width: number
  height: number
}

/** A page is drawn in pixels and hangs in the scene in units. Both formats have the same number of pixels per unit. */
export const PIXELS_PER_UNIT = 700

export interface PageFormat {
  name: 'wide' | 'tall'
  width: number
  height: number
  rings: number
  art: Box
  /** The days, without the row of weekday names above them. */
  grid: Box
  /** Days are too small for text and show marks instead. */
  isCompact: boolean
}

/** For screens that are wider than high: the picture on the left, the month on the right. */
export const WIDE: PageFormat = {
  name: 'wide',
  width: 2310,
  height: 1400,
  rings: 30,
  art: { x: 0, y: 0, width: 820, height: 1400 },
  grid: { x: 884, y: 224, width: 1358, height: 1056 },
  isCompact: false,
}

/** For phones: the picture on top, the month below. */
export const TALL: PageFormat = {
  name: 'tall',
  width: 1400,
  height: 2140,
  rings: 18,
  art: { x: 0, y: 0, width: 1400, height: 760 },
  grid: { x: 49, y: 890, width: 1302, height: 1080 },
  isCompact: true,
}

export const formatFor = (width: number, height: number) => (width / height < 0.85 ? TALL : WIDE)

/** Empty cells before the first of the month. */
const offset = (month: Month) => weekday(firstDay(month))

export const rowsOf = (month: Month) => Math.ceil((offset(month) + daysIn(month)) / 7)

/** The cell at a place in the grid, counted from the top left. */
export function cellAt(format: PageFormat, month: Month, index: number): Box {
  const width = format.grid.width / 7
  const height = format.grid.height / rowsOf(month)

  return { x: format.grid.x + (index % 7) * width, y: format.grid.y + Math.floor(index / 7) * height, width, height }
}

export const cellOf = (format: PageFormat, date: IsoDate, month: Month): Box =>
  cellAt(format, month, offset(month) + dayOfMonth(date) - 1)

/** What a mark on a day covers. In a wide cell the text begins at the left edge, so the mark begins before it. */
export function markOf(format: PageFormat, date: IsoDate, month: Month): Box {
  const { x, y, width, height } = cellOf(format, date, month)
  const [left, right] = format.isCompact ? [4, 4] : [-8, 12]

  return { x: x + left, y: y + 4, width: width - left - right, height: height - 8 }
}

/** The four sides of a box, each as a thin box. */
export const sidesOf = ({ x, y, width, height }: Box, thickness: number): Box[] => [
  { x, y, width, height: thickness },
  { x, y: y + height - thickness, width, height: thickness },
  { x, y, width: thickness, height },
  { x: x + width - thickness, y, width: thickness, height },
]

/** Every cell of the page with its date, including the days of the months before and after. */
export function cellsOf(format: PageFormat, month: Month) {
  return Array.from({ length: rowsOf(month) * 7 }, (_, index) => ({
    index,
    date: addDays(firstDay(month), index - offset(month)),
    isInMonth: index >= offset(month) && index < offset(month) + daysIn(month),
    box: cellAt(format, month, index),
  }))
}

export type Target = { kind: 'next' } | { kind: 'previous' } | { kind: 'day'; date: IsoDate } | { kind: 'page' }

const CORNER = 434

/** What lies at a point on the page. Days come first, so the corner never takes a day away. */
export function targetAt(format: PageFormat, month: Month, x: number, y: number): Target {
  const day = cellsOf(format, month).find(
    ({ box, isInMonth }) => isInMonth && x >= box.x && x < box.x + box.width && y >= box.y && y < box.y + box.height,
  )

  if (day) {
    return { kind: 'day', date: day.date }
  }

  if (format.width - x + (format.height - y) < CORNER) {
    return { kind: 'next' }
  }

  return x < CORNER && y > format.height - 130 ? { kind: 'previous' } : { kind: 'page' }
}
