import { useEffect, useEffectEvent, useRef } from 'react'

const depthOfHistory = () => (window.history.state as { depth?: number } | null)?.depth ?? 0

/** Returns whether the history is on its way back, which takes a moment. */
function adjustHistory(depth: number) {
  const there = depthOfHistory()

  for (let next = there + 1; next <= depth; next++) {
    window.history.pushState({ depth: next }, '')
  }

  if (there > depth) {
    window.history.go(depth - there)
  }

  return there > depth
}

/**
 * The back button of a phone, a remote control or a browser leaves what was opened last. For that the history has
 * one entry for each thing that is open.
 */
export function useBackButton(depth: number, onBack: (depth: number) => void) {
  const isOwnStep = useRef(false)

  const step = useEffectEvent(() => {
    const there = depthOfHistory()

    if (there < depth && !isOwnStep.current) {
      onBack(there)
    } else {
      // Something may have opened while the history went back. And going forward cannot open anything again.
      isOwnStep.current = adjustHistory(depth)
    }
  })

  useEffect(() => {
    isOwnStep.current ||= adjustHistory(depth)
  }, [depth])

  useEffect(() => {
    const listener = () => step()
    window.addEventListener('popstate', listener)
    return () => window.removeEventListener('popstate', listener)
  }, [])
}
