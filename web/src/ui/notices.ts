import { useSyncExternalStore } from 'react'

const VISIBLE_MS = 5000

let text: string | null = null
let timer: ReturnType<typeof setTimeout> | undefined
const listeners = new Set<() => void>()

function show(next: string | null) {
  text = next
  listeners.forEach((listener) => listener())
}

/** Shows a short message for a few seconds. */
export function notify(message: string) {
  clearTimeout(timer)
  timer = setTimeout(() => show(null), VISIBLE_MS)
  show(message)
}

export const useNotice = () =>
  useSyncExternalStore(
    (listener) => {
      listeners.add(listener)
      return () => listeners.delete(listener)
    },
    () => text,
  )
