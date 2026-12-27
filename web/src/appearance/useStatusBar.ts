import { useEffect } from 'react'
import type { Color } from './color.ts'

declare global {
  interface Window {
    /** Only in the app for Android, see MainActivity.kt. */
    DayWellStatusBar?: { setColor(color: string, isDark: boolean): void }
  }
}

/** Tells the phone what is behind its clock and its battery, so that they can be read there. */
export function useStatusBar(color: Color, isDark: boolean) {
  useEffect(() => window.DayWellStatusBar?.setColor(color, isDark), [color, isDark])
}
