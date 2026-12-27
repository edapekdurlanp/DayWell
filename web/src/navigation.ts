import { useEffect, useRef, useState } from 'react'
import type { Occurrence } from './api/types.ts'
import { dateOf, type IsoDate } from './calendar/dates.ts'

/** What the panel can show. */
export type View =
  | { name: 'day'; date: IsoDate }
  | { name: 'block'; id: string; date: IsoDate }
  | { name: 'newEvent'; date: IsoDate; start: number }
  | { name: 'event'; occurrence: Occurrence }
  | { name: 'newTask' }
  | { name: 'task'; id: string }
  | { name: 'tasks' }
  | { name: 'settings' }
  | { name: 'login' }
  | { name: 'register' }
  | { name: 'forgotPassword' }
  | { name: 'newPassword'; user: string; token: string }

export interface Navigation {
  /** Shows a view on top of the current one. */
  open(view: View): void
  /** Shows a view instead of everything that is open. */
  show(view: View): void
  back(): void
  close(): void
}

/** The views that lie on top of each other in the panel. */
export function useNavigation(initial: View | null, onShowDay: (date: IsoDate) => void) {
  // A closed panel keeps its views, because it is still visible while it slides away.
  const [{ views, isOpen }, setState] = useState({ views: initial ? [initial] : [], isOpen: initial !== null })
  const opener = useRef<Element | null>(null)

  useEffect(() => {
    if (!isOpen && opener.current instanceof HTMLElement) {
      opener.current.focus({ preventScroll: true })
    }
  }, [isOpen])

  function change(next: (views: View[]) => View[], view: View) {
    if (!isOpen) {
      opener.current = document.activeElement
    }

    if (view.name === 'day') {
      onShowDay(view.date)
    }

    setState((state) => ({ views: next(state.isOpen ? state.views : []), isOpen: true }))
  }

  const navigation: Navigation = {
    open: (view) => change((current) => [...current, view], view),
    show: (view) => change(() => [view], view),
    back: () => setState((state) => (state.views.length > 1 ? { ...state, views: state.views.slice(0, -1) } : { ...state, isOpen: false })),
    close: () => setState((state) => ({ ...state, isOpen: false })),
  }

  return { view: views.at(-1), isOpen, day: isOpen ? (views.map(dayOf).findLast(Boolean) ?? null) : null, navigation }
}

const dayOf = (view: View) => ('date' in view ? view.date : view.name === 'event' ? dateOf(view.occurrence.start) : null)
