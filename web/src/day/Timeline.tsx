import { useEffect, useRef, useState, type CSSProperties, type KeyboardEvent, type PointerEvent } from 'react'
import type { Settings } from '../api/types.ts'
import { clock, duration, localTime, minutesInto, minutesOf, weekday, type IsoDate, type Now } from '../calendar/dates.ts'
import { visibleHours, type DayItem } from './dayPlan.ts'
import './timeline.css'

interface Props {
  date: IsoDate
  now: Now
  settings: Settings
  /** Must stay the same array until something on the day changes. */
  items: DayItem[]
  onOpen(item: DayItem): void
  onMove(blockId: string, start: number): void
  /** A click on an empty hour. */
  onPickHour(start: number): void
}

const STEP = 15
const DRAG_THRESHOLD = 4
const NOW = 'now'

/** The hours of one day. Blocks can be dragged with the mouse; without one, their panel has a form for that. */
export function Timeline({ date, now, settings, items, onOpen, onMove, onPickHour }: Props) {
  const hours = useRef<HTMLDivElement>(null)
  const grabbedAt = useRef<number | null>(null)
  const wasDragged = useRef(false)
  const [lastDrag, setDragged] = useState<{ key: string; start: number; items: DayItem[] } | null>(null)

  // A dropped block waits where it is until the day has changed. Then it stands in its new place by itself.
  const dragged = lastDrag?.items === items ? lastDrag : null

  const { from, to } = visibleHours(items, settings)
  const share = (minutes: number) => `${((minutes - from) / (to - from)) * 100}%`
  const place = (start: number, end: number): CSSProperties => ({ top: share(start), height: `${((end - start) / (to - from)) * 100}%` })

  /** Seen from this day: negative before it begins, more than 24 hours when it is over. */
  const minutesNow = minutesInto(date, localTime(now.date, now.minutes))
  const canDrag = ({ block, start }: DayItem) => block !== undefined && !block.isTaskCompleted && start > minutesNow

  // What matters most is in the middle: the first proposed place, or else the present, with what comes next below it.
  const mostImportant = items.find((item) => item.isProposed)?.key ?? NOW
  useEffect(() => {
    const element = hours.current?.querySelector<HTMLElement>(`[data-key="${mostImportant}"]`)
    const view = hours.current?.parentElement

    if (element && view) {
      view.scrollTop = element.offsetTop + element.offsetHeight / 2 - view.clientHeight / 2
    }
  }, [mostImportant])

  function startOf(event: PointerEvent, item: DayItem) {
    const pixels = event.clientY - (grabbedAt.current ?? event.clientY)
    const minutes = (pixels / (hours.current?.offsetHeight ?? 1)) * (to - from)
    const earliest = Math.max(from, Math.ceil(minutesNow / STEP) * STEP)
    const snapped = Math.round((item.start + minutes) / STEP) * STEP

    return Math.min(to - (item.end - item.start), Math.max(earliest, snapped))
  }

  function grab(event: PointerEvent, item: DayItem) {
    // On a touch screen this movement scrolls the day.
    if (event.button === 0 && event.pointerType !== 'touch' && canDrag(item)) {
      event.currentTarget.setPointerCapture(event.pointerId)
      grabbedAt.current = event.clientY
    }
  }

  function drag(event: PointerEvent, item: DayItem) {
    if (grabbedAt.current !== null && (dragged || Math.abs(event.clientY - grabbedAt.current) > DRAG_THRESHOLD)) {
      setDragged({ key: item.key, start: startOf(event, item), items })
    }
  }

  function drop(item: DayItem) {
    grabbedAt.current = null

    if (!dragged) {
      return
    }

    // The browser sends a click right after this, which must not open the block.
    wasDragged.current = true
    setTimeout(() => (wasDragged.current = false))

    if (item.block && dragged.start !== item.start) {
      onMove(item.block.id, dragged.start)
    } else {
      setDragged(null)
    }
  }

  function cancel() {
    grabbedAt.current = null
    setDragged(null)
  }

  /** Above the first block and below the last one, the arrows of a remote control leave the hours at once. */
  function skipEmptyHours({ key, currentTarget: block }: KeyboardEvent) {
    const view = hours.current?.parentElement
    const blocks = [...(hours.current?.querySelectorAll('.item:enabled') ?? [])]

    if (key === 'ArrowUp' && block === blocks[0]) {
      view?.scrollTo({ top: 0 })
    } else if (key === 'ArrowDown' && block === blocks.at(-1)) {
      view?.scrollTo({ top: view.scrollHeight })
    }
  }

  const hasBreak = settings.breakStart && settings.breakEnd && settings.planDays.includes(weekday(date) + 1)

  return (
    // What scrolls has to take the focus itself, or a remote control does not get to anything inside.
    // oxlint-disable-next-line jsx-a11y/no-noninteractive-tabindex
    <section className="timeline" aria-label="Günün saatleri" tabIndex={0}>
      <div className="hours" ref={hours} style={{ '--hours': (to - from) / 60 } as CSSProperties}>
        {Array.from({ length: (to - from) / 60 }, (_, i) => from + i * 60).map((hour) => (
          // For the mouse only. The button below the day does the same.
          <button
            key={hour} type="button" className="hour" tabIndex={-1} aria-hidden="true"
            style={place(hour, hour + 60)} onClick={() => onPickHour(hour)}
          >
            <span>{clock(hour)}</span>
          </button>
        ))}

        {hasBreak && (
          <div className="item is-break" style={place(minutesOf(settings.breakStart ?? ''), minutesOf(settings.breakEnd ?? ''))}>
            <span>Öğle arası</span>
          </div>
        )}

        {items.map((item) => {
          const start = dragged?.key === item.key ? dragged.start : item.start
          const end = start + item.end - item.start
          const isPast = end <= minutesNow

          return (
            <button
              key={item.key}
              data-key={item.key}
              type="button"
              className={classOf(item, { isPast, canDrag: canDrag(item), isDragged: dragged?.key === item.key })}
              style={{
                ...place(start, end),
                '--column': item.column,
                '--columns': item.columns,
              } as CSSProperties}
              aria-label={describe(item)}
              disabled={item.isProposed}
              onPointerDown={(event) => grab(event, item)}
              onPointerMove={(event) => drag(event, item)}
              onPointerUp={() => drop(item)}
              onPointerCancel={cancel}
              onKeyDown={skipEmptyHours}
              onClick={() => !wasDragged.current && onOpen(item)}
            >
              <span>{item.title}</span>
              {item.columns === 1 && <small>{clock(start)} – {clock(end)}</small>}
            </button>
          )
        })}

        {minutesNow > from && minutesNow < to && <div className="now" data-key={NOW} style={{ top: share(minutesNow) }} />}
      </div>
    </section>
  )
}

function classOf(item: DayItem, { isPast, canDrag, isDragged }: { isPast: boolean; canDrag: boolean; isDragged: boolean }) {
  return [
    'item',
    item.event ? 'is-event' : 'is-task',
    item.isProposed && 'is-proposed',
    item.isInConflict && 'is-in-conflict',
    item.block?.isTaskCompleted && 'is-done',
    item.end - item.start < 30 && 'is-short',
    isPast && 'is-past',
    canDrag && 'can-drag',
    isDragged && 'is-dragged',
  ].filter(Boolean).join(' ')
}

const describe = (item: DayItem) =>
  [
    `${item.title}, ${clock(item.start)} – ${clock(item.end)}`,
    item.event ? 'etkinlik' : `${duration(item.end - item.start)} iş`,
    item.block?.isPinned && 'sabit',
    item.block?.isTaskCompleted && 'bitti',
    item.isProposed && 'önerilen yer',
    item.isInConflict && 'çakışıyor',
  ].filter(Boolean).join(', ')
