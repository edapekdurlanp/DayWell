import { useEffect, useEffectEvent, useRef, useState, type PointerEvent } from 'react'
import type { IsoDate, Month } from '../calendar/dates.ts'
import type { MonthPage } from '../calendar/monthPage.ts'
import { DeskCalendar, type Insets } from './DeskCalendar.ts'
import { loadFonts } from './drawPage.ts'
import { formatFor, type PageFormat } from './format.ts'

interface Props {
  month: Month
  /** The months to print. The rest of the calendar stays empty. */
  pages: MonthPage[]
  today: IsoDate
  selected: IsoDate | null
  /** The day that has the keyboard focus. */
  focused: IsoDate | null
  /** Pixels at the right edge that a panel covers. */
  panelWidth: number
  background: string
  onOpenDay(date: IsoDate): void
  onTurn(by: number): void
  /** Called when a page begins to turn, with the time it takes in milliseconds. */
  onPageTurn(duration: number): void
  /** Called if this browser cannot draw in three dimensions. */
  onUnavailable(): void
}

/** A swipe has to be at least this long to turn the page. */
const SWIPE = 50

/** What a phone needs at the edges of its screen, in pixels. */
function readInsets(): Insets {
  const style = getComputedStyle(document.documentElement)
  const read = (side: string) => parseFloat(style.getPropertyValue(`--inset-${side}`)) || 0
  return { top: read('top'), right: read('right'), bottom: read('bottom'), left: read('left') }
}

/** Connects the desk calendar, which knows nothing about React, to the app. */
export default function Calendar3D(props: Props) {
  const { month, pages, today, selected, focused, panelWidth, background, onOpenDay, onTurn, onPageTurn } = props
  const container = useRef<HTMLDivElement>(null)
  const touchStart = useRef<number | null>(null)
  const [format, setFormat] = useState<PageFormat>()
  const [calendar, setCalendar] = useState<DeskCalendar | null>(null)

  const create = useEffectEvent((element: HTMLElement, used: PageFormat) => {
    try {
      const reducedMotion = matchMedia('(prefers-reduced-motion: reduce)').matches
      return new DeskCalendar(element, { format: used, month, today, background, reducedMotion, onPageTurn })
    } catch {
      props.onUnavailable()
      return null
    }
  })

  // The text on the pages is drawn once, so its font has to be there first.
  useEffect(() => {
    const chooseFormat = () => setFormat(formatFor(window.innerWidth, window.innerHeight))
    let isWaiting = true

    loadFonts().catch(() => undefined).then(() => isWaiting && chooseFormat())
    window.addEventListener('resize', chooseFormat)

    return () => {
      isWaiting = false
      window.removeEventListener('resize', chooseFormat)
    }
  }, [])

  useEffect(() => {
    const created = format && container.current ? create(container.current, format) : null

    if (!created) {
      return
    }

    const resize = () => created.resize(window.innerWidth, window.innerHeight, readInsets())
    resize()
    window.addEventListener('resize', resize)
    setCalendar(created)

    return () => {
      window.removeEventListener('resize', resize)
      setCalendar(null)
      created.dispose()
    }
  }, [format])

  useEffect(() => pages.forEach((page) => calendar?.setPage(page)), [calendar, pages])
  useEffect(() => calendar?.setToday(today), [calendar, today])
  useEffect(() => calendar?.turnTo(month), [calendar, month])
  useEffect(() => calendar?.select(selected), [calendar, selected])
  useEffect(() => calendar?.setPanelWidth(panelWidth), [calendar, panelWidth])
  useEffect(() => calendar?.setBackground(background), [calendar, background])
  useEffect(() => calendar?.focus(focused), [calendar, focused])

  function move(event: PointerEvent<HTMLElement>) {
    if (event.pointerType !== 'touch') {
      const target = calendar?.hover(event.clientX, event.clientY)
      event.currentTarget.style.cursor = !target || target.kind === 'page' ? '' : 'pointer'
    }
  }

  function release(event: PointerEvent) {
    const swiped = touchStart.current === null ? 0 : event.clientX - touchStart.current
    touchStart.current = null

    if (Math.abs(swiped) > SWIPE) {
      onTurn(swiped < 0 ? 1 : -1)
      return
    }

    const target = calendar?.targetAt(event.clientX, event.clientY)

    if (target?.kind === 'day') {
      onOpenDay(target.date)
    } else if (target?.kind === 'next' || target?.kind === 'previous') {
      onTurn(target.kind === 'next' ? 1 : -1)
    }
  }

  return (
    <div
      ref={container}
      className="calendar-3d"
      // Everything on it is also in the month grid, which screen readers can read.
      aria-hidden="true"
      onPointerMove={move}
      onPointerLeave={() => calendar?.leave()}
      onPointerDown={(event) => (touchStart.current = event.pointerType === 'touch' ? event.clientX : null)}
      onPointerUp={(event) => event.button === 0 && release(event)}
    />
  )
}
