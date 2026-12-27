import { useEffect, useRef, type CSSProperties } from 'react'
import { playPageTurn } from '../sound/pageSound.ts'
import { BACKGROUNDS } from './background.ts'
import { setPreferences, usePreferences } from './preferences.ts'
import './appearance.css'

/** The color behind the calendar and the sound of its pages. */
export function Appearance() {
  const { background, hasSound } = usePreferences()
  const menu = useRef<HTMLDetailsElement>(null)
  const isOwnColor = !BACKGROUNDS.some(([color]) => color === background)

  // It closes like every menu: with a click somewhere else or with Escape.
  useEffect(() => {
    function closeOutside(event: PointerEvent) {
      if (menu.current && !menu.current.contains(event.target as Node)) {
        menu.current.open = false
      }
    }

    function closeWithKey(event: KeyboardEvent) {
      if (event.key === 'Escape' && menu.current?.open) {
        // The next Escape closes the panel.
        event.stopPropagation()
        menu.current.open = false
        menu.current.querySelector('summary')?.focus()
      }
    }

    window.addEventListener('pointerdown', closeOutside)
    window.addEventListener('keydown', closeWithKey, { capture: true })

    return () => {
      window.removeEventListener('pointerdown', closeOutside)
      window.removeEventListener('keydown', closeWithKey, { capture: true })
    }
  }, [])

  return (
    <details ref={menu} className="appearance">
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
