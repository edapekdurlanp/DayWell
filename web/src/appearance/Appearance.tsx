import { useEffect, useEffectEvent, useRef, type CSSProperties } from 'react'
import { playPageTurn } from '../sound/pageSound.ts'
import { BACKGROUNDS } from './background.ts'
import { setPreferences, usePreferences } from './preferences.ts'
import './appearance.css'

interface Props {
  isOpen: boolean
  onToggle(isOpen: boolean): void
}

/** The color behind the calendar and the sound of its pages. */
export function Appearance({ isOpen, onToggle }: Props) {
  const { background, hasSound } = usePreferences()
  const menu = useRef<HTMLDetailsElement>(null)
  const isOwnColor = !BACKGROUNDS.some(([color]) => color === background)

  // It closes like every menu: with a click somewhere else or with Escape.
  const closeOutside = useEffectEvent((event: PointerEvent) => {
    if (isOpen && !menu.current?.contains(event.target as Node)) {
      onToggle(false)
    }
  })

  const closeWithKey = useEffectEvent((event: KeyboardEvent) => {
    if (isOpen && event.key === 'Escape') {
      // The next Escape closes the panel.
      event.stopPropagation()
      onToggle(false)
      menu.current?.querySelector('summary')?.focus()
    }
  })

  useEffect(() => {
    const press = (event: PointerEvent) => closeOutside(event)
    const type = (event: KeyboardEvent) => closeWithKey(event)
    window.addEventListener('pointerdown', press)
    window.addEventListener('keydown', type, { capture: true })

    return () => {
      window.removeEventListener('pointerdown', press)
      window.removeEventListener('keydown', type, { capture: true })
    }
  }, [])

  return (
    <details ref={menu} className="appearance" open={isOpen} onToggle={(event) => onToggle(event.currentTarget.open)}>
      <summary className="button is-white"><span>Görünüm</span></summary>

      <div className="appearance-menu">
        <fieldset className="swatches">
          <legend>Arka plan</legend>
          {BACKGROUNDS.map(([color, name]) => (
            <label key={color} className="swatch" title={name} style={{ '--swatch': color } as CSSProperties}>
              <input
                type="radio" name="background" aria-label={name}
                checked={color === background} onChange={() => setPreferences({ background: color })}
              />
            </label>
          ))}
          <label className={isOwnColor ? 'swatch is-own is-chosen' : 'swatch is-own'} title="Kendi rengini seç">
            <input
              type="color" aria-label="Kendi rengini seç"
              value={background} onChange={(event) => setPreferences({ background: event.target.value })}
            />
          </label>
        </fieldset>

        <label className="check">
          <input
            type="checkbox" checked={hasSound}
            onChange={(event) => {
              setPreferences({ hasSound: event.target.checked })
              void playPageTurn(0)
            }}
          />
          Sayfa çevirme sesi
        </label>
      </div>
    </details>
  )
}
