import { dayOfMonth, monthName, WEEKDAYS_SHORT, yearOf, type IsoDate } from '../calendar/dates.ts'
import type { MonthPage, PageDay, PageLine } from '../calendar/monthPage.ts'
import { drawArtwork, inkOf } from './artwork.ts'
import { cellsOf, rowsOf, type Box, type PageFormat } from './format.ts'

const INK = '#17181c'
const RED = '#d8342b'
const MINT = '#a4ead2'
const PAPER = '#fdfdfb'
const GREY = '#6d6f77'
const SUNDAY = 6

type Stretch = 'extra-condensed' | 'condensed' | 'normal' | 'expanded'

const font = (weight: number, stretch: Stretch, size: number) =>
  `${weight} ${stretch} ${size}px "Archivo Variable", "Segoe UI", sans-serif`

/** A canvas uses a web font only if it has been loaded before. */
export const loadFonts = () =>
  Promise.all(
    [font(400, 'expanded', 40), font(600, 'condensed', 40), font(700, 'normal', 40), font(800, 'expanded', 40)].map(
      // The sample makes the browser load both files, basic Latin and the one with ğ, ş and İ.
      (used) => document.fonts.load(used, 'Ağşıİ1'),
    ),
  )

/** Draws the front of a page: the picture, the month and what is planned on its days. */
export function drawPage(c: CanvasRenderingContext2D, format: PageFormat, page: MonthPage, today: IsoDate) {
  c.save()
  c.clearRect(0, 0, format.width, format.height)
  c.beginPath()
  c.roundRect(0, 0, format.width, format.height, 8)
  c.clip()
  c.fillStyle = PAPER
  c.fillRect(0, 0, format.width, format.height)

  drawArtwork(c, format.art, page.month % 12)
  drawTitle(c, format, page)
  drawWeekdays(c, format)

  for (const { index, date, isInMonth, box } of cellsOf(format, page.month)) {
    if (index > 0 && index % 7 === 0) {
      c.fillStyle = '#17181c2b'
      c.fillRect(format.grid.x, box.y, format.grid.width, 2)
    }

    const day = isInMonth ? page.days[dayOfMonth(date) - 1] : undefined
    drawNumber(c, format, box, date, index % 7, { day, isToday: isInMonth && date === today })

    if (day && format.isCompact) {
      drawMarks(c, box, day)
    } else if (day) {
      drawLines(c, box, day, rowsOf(page.month) > 5 ? 74 : 86)
    }
  }

  drawNeighbours(c, format, page)
  punchHoles(c, format)
  c.restore()
}

function text(c: CanvasRenderingContext2D, value: string, x: number, y: number, style: string, colour: string, align: CanvasTextAlign = 'left') {
  c.font = style
  c.fillStyle = colour
  c.textAlign = align
  c.fillText(value, x, y)
}

/** The largest font up to a size in which the text is not wider than allowed. */
function fit(c: CanvasRenderingContext2D, value: string, width: number, fontOf: (size: number) => string, largest: number) {
  let size = largest

  for (c.font = fontOf(size); c.measureText(value).width > width; c.font = fontOf(size)) {
    size--
  }

  return fontOf(size)
}

function drawTitle(c: CanvasRenderingContext2D, format: PageFormat, { month }: MonthPage) {
  const name = monthName(month)
  const ink = inkOf(month % 12)
  const style = fit(c, name, format.art.width - 120, (size) => font(800, 'expanded', size), format.isCompact ? 170 : 146)

  text(c, name, 58, format.isCompact ? 246 : 232, style, ink)
  text(c, String(yearOf(month)), 62, format.isCompact ? 334 : 306, font(400, 'expanded', format.isCompact ? 68 : 56), ink)
}

function drawWeekdays(c: CanvasRenderingContext2D, { grid, isCompact }: PageFormat) {
  const cell = grid.width / 7

  WEEKDAYS_SHORT.forEach((name, column) => {
    const colour = column === SUNDAY ? RED : INK
    if (isCompact) {
      text(c, name, grid.x + (column + 0.5) * cell, grid.y - 30, font(600, 'normal', 44), colour, 'center')
    } else {
      text(c, name, grid.x + column * cell + 4, grid.y - 26, font(600, 'normal', 29), colour)
    }
  })

  c.fillStyle = INK
  c.fillRect(grid.x, grid.y - 4, grid.width, 5)
}

function drawNumber(
  c: CanvasRenderingContext2D,
  { isCompact }: PageFormat,
  box: Box,
  date: IsoDate,
  column: number,
  { day, isToday }: { day?: PageDay; isToday: boolean },
) {
  const label = String(dayOfMonth(date))
  const size = isCompact ? 66 : 44
  const style = font(700, 'expanded', size)
  c.font = style
  const width = c.measureText(label).width
  const x = isCompact ? box.x + (box.width - width) / 2 : box.x + 6
  const baseline = box.y + (isCompact ? 100 : 60)

  if (isToday) {
    c.fillStyle = RED
    c.beginPath()
    c.arc(x + width / 2, baseline - size * 0.36, size * 0.9, 0, Math.PI * 2)
    c.fill()
  }

  const colour = !day ? '#17181c38' : isToday ? '#ffffff' : column === SUNDAY || day.isHoliday ? RED : INK
  text(c, label, x, baseline, style, colour)
}

/** One or two entries of the day in words, and how many more there are. */
function drawLines(c: CanvasRenderingContext2D, box: Box, day: PageDay, top: number) {
  const width = box.width - 22

  if (day.more > 0) {
    text(c, `+${day.more}`, box.x + box.width - 26, box.y + 56, font(600, 'normal', 27), GREY, 'right')
  }

  day.lines.forEach((line, i) => {
    const y = box.y + top + i * 42

    if (line.kind === 'holiday') {
      text(c, line.text, box.x + 6, y + 27, fit(c, line.text, width, (size) => font(600, 'extra-condensed', size), 31), RED)
      return
    }

    const indent = drawEntryShape(c, line.kind, box.x, y, width)
    const style = font(600, 'condensed', 28)
    c.font = style
    text(c, shorten(c, line.text, width - 20), box.x + indent, y + 27, style, line.kind === 'done' ? GREY : INK)
  })
}

/** Events have a bar in front, planned tasks a green field behind them. Returns where the text begins. */
function drawEntryShape(c: CanvasRenderingContext2D, kind: PageLine['kind'], x: number, y: number, width: number) {
  if (kind === 'event') {
    c.fillStyle = INK
    c.fillRect(x + 6, y + 3, 5, 29)
    return 21
  }

  c.beginPath()
  c.roundRect(x + 2, y, width, 35, 5)
  c.fillStyle = kind === 'done' ? '#17181c12' : MINT
  c.fill()
  return 12
}

function shorten(c: CanvasRenderingContext2D, value: string, width: number) {
  let result = value
  while (result.length > 1 && c.measureText(result).width > width) {
    result = result.slice(0, -1)
  }
  return result
}

/** On small pages every entry is a short bar in the colour it has elsewhere. */
function drawMarks(c: CanvasRenderingContext2D, box: Box, day: PageDay) {
  const shown = day.marks.slice(0, 4)
  const size = 28
  const gap = 8
  const start = box.x + (box.width - shown.length * (size + gap) + gap) / 2

  shown.forEach((kind, i) => {
    c.beginPath()
    c.roundRect(start + i * (size + gap), box.y + 140, size, 16, 4)
    c.fillStyle = kind === 'event' ? INK : kind === 'done' ? '#17181c30' : '#4fc79c'
    c.fill()
  })
}

/** The names of the months before and after, in the corners that turn the page. */
function drawNeighbours(c: CanvasRenderingContext2D, format: PageFormat, { month }: MonthPage) {
  const style = font(700, 'normal', format.isCompact ? 50 : 32)
  const y = format.height - (format.isCompact ? 62 : 48)

  // On the wide page the left corner lies on the ground of the picture, which is dark in late autumn.
  const isOnDarkGround = !format.isCompact && [5, 9, 10].includes(month % 12)

  text(c, `‹ ${monthName(month - 1)}`, 58, y, style, isOnDarkGround ? '#ffffff' : INK)
  text(c, `${monthName(month + 1)} ›`, format.width - (format.isCompact ? 200 : 300), y, style, INK, 'right')
}

function punchHoles(c: CanvasRenderingContext2D, { width, rings }: PageFormat) {
  c.globalCompositeOperation = 'destination-out'
  for (let i = 0; i < rings; i++) {
    c.beginPath()
    c.roundRect((width * (i + 0.5)) / rings - 17, 24, 34, 22, 8)
    c.fill()
  }
}
