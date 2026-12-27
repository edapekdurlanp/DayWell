import { Component, lazy, Suspense, useEffect, useEffectEvent, useMemo, useState, type CSSProperties, type ReactNode } from 'react'
import { useCalendar, useSession } from './api/queries.ts'
import { Appearance } from './appearance/Appearance.tsx'
import { isDark, PAPER } from './appearance/background.ts'
import { usePreferences } from './appearance/preferences.ts'
import { useStatusBar } from './appearance/useStatusBar.ts'
import { BottomLine } from './BottomLine.tsx'
import { browserTimeZone, firstDay, monthOf, type IsoDate } from './calendar/dates.ts'
import { focusDay, MonthGrid } from './calendar/MonthGrid.tsx'
import { monthPage } from './calendar/monthPage.ts'
import { suggestedStart } from './events/eventDraft.ts'
import { useNavigation, type View } from './navigation.ts'
import { PanelContent } from './PanelContent.tsx'
import { playPageTurn } from './sound/pageSound.ts'
import { useNotice } from './ui/notices.ts'
import { useBackButton } from './ui/useBackButton.ts'
import { useMedia } from './ui/useMedia.ts'
import { useNow } from './ui/useNow.ts'
import './app.css'

// three.js is large, so the page appears first and the calendar follows.
const Calendar3D = lazy(() => import('./calendar3d/Calendar3D.tsx'))

const PANEL_WIDTH = 420
const PRINTED = [-1, 0, 1, 2]

export function App({ initialView }: { initialView: View | null }) {
  const session = useSession().data
  const user = session?.user ?? null
  const now = useNow(user?.timeZone ?? browserTimeZone())
  const thisMonth = monthOf(now.date)
  const { background } = usePreferences()

  const [month, setMonth] = useState(initialView?.name === 'day' ? monthOf(initialView.date) : thisMonth)
  const [focusedDay, setFocusedDay] = useState<IsoDate | null>(null)
  const [has3D, setHas3D] = useState(true)
  const [isMenuOpen, setIsMenuOpen] = useState(false)
  const { view, depth, day, navigation, leaveTo } = useNavigation(initialView, (date) => setMonth(monthOf(date)))
  const isOpen = depth > 0

  useBackButton(depth + (isMenuOpen ? 1 : 0), (left) => {
    setIsMenuOpen(false)
    leaveTo(left)
  })

  const calendar = useCalendar(month, user !== null)
  const data = user ? calendar.data : undefined
  const pages = useMemo(() => PRINTED.map((offset) => monthPage(month + offset, data)), [month, data])

  // On a phone the panel covers the whole calendar, so nothing has to make room.
  const isPhone = useMedia('(max-width: 700px), (max-height: 500px)')
  const panelWidth = isOpen && !isPhone ? PANEL_WIDTH : 0
  const isCovered = isOpen && isPhone
  useStatusBar(isCovered ? PAPER : background, !isCovered && isDark(background))

  const playTurn = (duration: number) => void playPageTurn(duration)

  function turn(by: number) {
    setMonth((current) => current + by)

    // The 3D calendar says itself when a page begins to turn.
    if (!has3D) {
      playTurn(0)
    }
  }

  const openDay = (date: IsoDate) => navigation.show({ name: 'day', date })
  useKeys({ isMenuOpen, onBack: isOpen ? navigation.back : null, onTurn: turn })

  function addEvent() {
    const date = day ?? (month === thisMonth ? now.date : firstDay(month))
    navigation.open({ name: 'newEvent', date, start: suggestedStart(date, now) })
  }

  return (
    <div className="app" style={{ '--panel-width': `${panelWidth}px` } as CSSProperties}>
      {has3D && (
        <Attempt onFail={() => setHas3D(false)}>
          <Suspense>
            <Calendar3D
              month={month}
              pages={pages}
              today={now.date}
              selected={day}
              focused={focusedDay}
              panelWidth={panelWidth}
              background={background}
              onOpenDay={openDay}
              onTurn={turn}
              onPageTurn={playTurn}
              onUnavailable={() => setHas3D(false)}
            />
          </Suspense>
        </Attempt>
      )}

      <header className="bar">
        <strong>DayWell</strong>
        {user && (
          <nav aria-label="Menü">
            <button type="button" className="button is-primary" onClick={addEvent}>Etkinlik ekle</button>
            <button type="button" className="button is-mint" onClick={() => navigation.open({ name: 'newTask' })}>İş ekle</button>
            <button type="button" className="button is-white" onClick={() => navigation.show({ name: 'tasks' })}>İşler</button>
            <button type="button" className="button is-white" onClick={() => navigation.show({ name: 'settings' })}>Ayarlar</button>
          </nav>
        )}
        <Appearance isOpen={isMenuOpen} onToggle={setIsMenuOpen} />
        {month !== thisMonth && <button type="button" className="button is-white today" onClick={() => setMonth(thisMonth)}>Bugüne dön</button>}
      </header>

      <MonthGrid
        page={pages[1] ?? monthPage(month)}
        today={now.date}
        selected={day}
        isHidden={has3D}
        onFocusDay={setFocusedDay}
        onOpenDay={openDay}
        onTurn={turn}
      />

      <BottomLine month={month} today={now.date} view={isOpen ? view : undefined} navigation={navigation} />

      <aside className={isOpen ? 'panel is-open' : 'panel'} aria-label="Ayrıntılar" inert={!isOpen}>
        {view && session && <PanelContent key={JSON.stringify(view)} view={view} session={session} now={now} navigation={navigation} />}
      </aside>

      <Notice />
    </div>
  )
}

function Notice() {
  const text = useNotice()
  return <output className={text ? 'notice is-visible' : 'notice'}>{text}</output>
}

/**
 * Escape leaves what is open. The left and right arrows turn the pages, and the others lead to the days, which is
 * how a remote control gets there. A control that is in use and an open menu keep their keys. Enter chooses an option:
 * a remote control has no space bar, and by itself the browser would send the form.
 */
function useKeys({ isMenuOpen, onBack, onTurn }: { isMenuOpen: boolean; onBack: (() => void) | null; onTurn(by: number): void }) {
  const press = useEffectEvent((event: KeyboardEvent) => {
    const isOn = (selector: string) => event.target instanceof Element && event.target.closest(selector) !== null
    const isFree = !isMenuOpen && !isOn(':focus-visible, input, select, .panel, .month-grid')
    const isInBar = !isMenuOpen && isOn('.bar')
    const option = event.target instanceof HTMLInputElement && ['radio', 'checkbox'].includes(event.target.type) ? event.target : null
    const leadsToDays = event.key === 'ArrowDown' ? isFree || isInBar : event.key === 'ArrowUp' && isOn('.bottom-line')

    if (event.key === 'Escape') {
      onBack?.()
    } else if (event.key === 'Enter' && option) {
      event.preventDefault()

      if (!event.repeat) {
        option.click()
      }
    } else if (leadsToDays) {
      event.preventDefault()
      focusDay()
    } else if (isFree && (event.key === 'ArrowLeft' || event.key === 'ArrowRight')) {
      onTurn(event.key === 'ArrowLeft' ? -1 : 1)
    }
  })

  useEffect(() => {
    const listener = (event: KeyboardEvent) => press(event)
    window.addEventListener('keydown', listener)
    return () => window.removeEventListener('keydown', listener)
  }, [])
}

/** If the 3D calendar cannot be loaded or drawn, the app goes on without it. */
class Attempt extends Component<{ onFail(): void; children: ReactNode }, { hasFailed: boolean }> {
  override state = { hasFailed: false }

  static getDerivedStateFromError() {
    return { hasFailed: true }
  }

  override componentDidCatch() {
    this.props.onFail()
  }

  override render() {
    return this.state.hasFailed ? null : this.props.children
  }
}
