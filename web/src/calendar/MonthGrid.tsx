import { useRef, useState, type KeyboardEvent } from 'react'
import {
  addDays, dayOfMonth, firstDay, longDate, monthName, monthOf, WEEKDAYS, WEEKDAYS_SHORT, weekday, yearOf, type IsoDate,
} from './dates.ts'
import type { MonthPage, PageDay } from './monthPage.ts'
import './monthGrid.css'

interface Props {
  page: MonthPage
  today: IsoDate
  selected: IsoDate | null
  /** The 3D calendar shows the same month, so this one is only there for the keyboard and for screen readers. */
  isHidden: boolean
  onFocusDay(date: IsoDate | null): void
  onOpenDay(date: IsoDate): void
  onTurn(by: number): void
}

const STEPS: Record<string, number> = { ArrowLeft: -1, ArrowRight: 1, ArrowUp: -7, ArrowDown: 7 }

/** The month as a table. One day can be reached with Tab, the others from there with the arrow keys. */
export function MonthGrid({ page, today, selected, isHidden, onFocusDay, onOpenDay, onTurn }: Props) {
  const table = useRef<HTMLTableElement>(null)
  const [focused, setFocused] = useState<IsoDate | null>(null)

  const isOnPage = (date: IsoDate | null) => date !== null && monthOf(date) === page.month
  const reachable = [focused, selected, today].find(isOnPage) ?? firstDay(page.month)

  function handleKey(event: KeyboardEvent, date: IsoDate) {
    const step = STEPS[event.key]

    if (event.key === 'PageUp' || event.key === 'PageDown') {
      onTurn(event.key === 'PageUp' ? -1 : 1)
    } else if (step) {
      const next = addDays(date, step)
      if (isOnPage(next)) {
        table.current?.querySelector<HTMLElement>(`[data-date="${next}"]`)?.focus()
      }
    } else {
      return
    }

    event.preventDefault()
    event.stopPropagation()
  }

  return (
    <section className={isHidden ? 'month-grid is-hidden' : 'month-grid'} aria-label="Takvim">
      <div className="month-grid-head">
        <button type="button" className="button is-quiet" onClick={() => onTurn(-1)}>‹ {monthName(page.month - 1)}</button>
        <h1 aria-live="polite">{monthName(page.month)} {yearOf(page.month)}</h1>
        <button type="button" className="button is-quiet" onClick={() => onTurn(1)}>{monthName(page.month + 1)} ›</button>
      </div>

      <table ref={table}>
        <thead>
          <tr>{WEEKDAYS_SHORT.map((name, i) => <th key={name} scope="col" abbr={WEEKDAYS[i]}>{name}</th>)}</tr>
        </thead>
        <tbody>
          {weeksOf(page).map((week, i) => (
            <tr key={i}>
              {week.map((day, column) => (
                <td key={column}>
                  {day && (
                    <button
                      type="button"
                      data-date={day.date}
                      tabIndex={day.date === reachable ? 0 : -1}
                      className={classOf(day, today, selected)}
                      aria-label={describe(day)}
                      aria-current={day.date === today ? 'date' : undefined}
                      onClick={() => onOpenDay(day.date)}
                      onKeyDown={(event) => handleKey(event, day.date)}
                      onFocus={() => { setFocused(day.date); onFocusDay(day.date) }}
                      onBlur={() => onFocusDay(null)}
                    >
                      <b>{dayOfMonth(day.date)}</b>
                      {day.lines.map((line, n) => <span key={n} className={`line is-${line.kind}`}>{line.text}</span>)}
                      {day.more > 0 && <small>+{day.more}</small>}
                    </button>
                  )}
                </td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </section>
  )
}

function weeksOf(page: MonthPage): (PageDay | undefined)[][] {
  const cells: (PageDay | undefined)[] = [...Array<undefined>(weekday(firstDay(page.month))), ...page.days]

  while (cells.length % 7 > 0) {
    cells.push(undefined)
  }

  return Array.from({ length: cells.length / 7 }, (_, week) => cells.slice(week * 7, (week + 1) * 7))
}

const classOf = (day: PageDay, today: IsoDate, selected: IsoDate | null) =>
  ['day', day.isHoliday && 'is-holiday', day.date === today && 'is-today', day.date === selected && 'is-selected']
    .filter(Boolean).join(' ')

const describe = (day: PageDay) =>
  [longDate(day.date), ...day.lines.map((line) => line.text), day.more > 0 && `${day.more} kayıt daha`]
    .filter(Boolean).join(', ')
