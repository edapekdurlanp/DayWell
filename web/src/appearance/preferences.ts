import { useSyncExternalStore } from 'react'
import { DEFAULT_BACKGROUND, paintBackground } from './background.ts'
import { isColor, type Color } from './color.ts'

/** What belongs to this device and not to the calendar: a dark picture on the television, a bright one on the phone. */
export interface Preferences {
  background: Color
  hasSound: boolean
}

const KEY = 'daywell.appearance'
const listeners = new Set<() => void>()
let current = read(stored())

/** Anything that is missing or that nobody could have chosen is replaced by the default. */
export function read(text: string | null): Preferences {
  let saved: Partial<Record<keyof Preferences, unknown>> | null = null

  try {
    saved = JSON.parse(text ?? 'null')
  } catch {
    // Not ours.
  }

  return {
    background: isColor(saved?.background) ? saved.background : DEFAULT_BACKGROUND,
    hasSound: saved?.hasSound !== false,
  }
}

function stored() {
  try {
    return localStorage.getItem(KEY)
  } catch {
    return null
  }
}

export const preferences = () => current

export function setPreferences(changes: Partial<Preferences>) {
  current = { ...current, ...changes }
  paintBackground(current.background)
  listeners.forEach((listener) => listener())

  try {
    localStorage.setItem(KEY, JSON.stringify(current))
  } catch {
    // A browser that stores nothing forgets the choice when the page is closed.
  }
}

export const usePreferences = () =>
  useSyncExternalStore(
    (listener) => {
      listeners.add(listener)
      return () => listeners.delete(listener)
    },
    preferences,
  )
