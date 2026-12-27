import { useEffect } from 'react'

declare global {
  interface Window {
    /** Only in the app for Android, see MainActivity.kt. */
    DayWellStatusBar?: { setDark(isDark: boolean): void }
  }
}

/** The app reaches behind the clock and the battery of the phone, which have to be readable on it. */
export function useStatusBar(isDark: boolean) {
  useEffect(() => window.DayWellStatusBar?.setDark(isDark), [isDark])
}
