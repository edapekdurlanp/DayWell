import { useEffect, useState } from 'react'
import { nowIn, type Now } from '../calendar/dates.ts'

const REFRESH_MS = 10_000

/** What the clock shows in a time zone, up to date within a few seconds. */
export function useNow(timeZone: string): Now {
  const [moment, setMoment] = useState(() => new Date())

  useEffect(() => {
    const timer = setInterval(() => setMoment(new Date()), REFRESH_MS)
    return () => clearInterval(timer)
  }, [])

  return nowIn(timeZone, moment)
}
