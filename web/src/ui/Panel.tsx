import { useEffect, useRef, type ReactNode } from 'react'
import './panel.css'

interface Props {
  title: string
  /** Label of the button that leaves the panel. */
  leave: string
  onLeave(): void
  children: ReactNode
}

/** The frame of everything that opens at the right. Moves the focus into it, so the keyboard follows. */
export function Panel({ title, leave, onLeave, children }: Props) {
  const frame = useRef<HTMLDivElement>(null)

  useEffect(() => {
    const start = frame.current?.querySelector<HTMLElement>('[data-start]') ?? frame.current?.querySelector('h2')
    start?.focus({ preventScroll: true })
  }, [])

  return (
    <div className="panel-frame" ref={frame}>
      <header>
        <h2 tabIndex={-1}>{title}</h2>
        <button type="button" className="button is-quiet" onClick={onLeave}>{leave}</button>
      </header>
      {children}
    </div>
  )
}
