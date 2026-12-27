import { contrast, fromHsl, toHsl, type Color } from './color.ts'

export const BACKGROUNDS: [color: Color, name: string][] = [
  ['#74bbdc', 'Gökyüzü'],
  ['#8ecfb4', 'Nane'],
  ['#b3c394', 'Çimen'],
  ['#e6d5b0', 'Kum'],
  ['#f0b896', 'Şeftali'],
  ['#e8aebb', 'Gül'],
  ['#b9ace0', 'Lavanta'],
  ['#c4c9cf', 'Bulut'],
  ['#26365c', 'Gece'],
]

export const DEFAULT_BACKGROUND: Color = '#74bbdc'

/** The color of the panels. */
export const PAPER: Color = '#fdfdfb'

const INK = '#17181c'
const WHITE = '#ffffff'

export interface Tones {
  /** Where the light falls, a little left of the middle. */
  light: Color
  base: Color
  /** Towards the edges. */
  dark: Color
  /** For text that stands directly on the background. */
  text: Color
}

/** One color becomes a soft light from above, however bright or dark it is. */
export function tonesOf(base: Color): Tones {
  const hsl = toHsl(base)
  const { lightness } = hsl
  const at = (value: number) => fromHsl({ ...hsl, lightness: value })
  const dark = at(lightness - Math.min(0.13, lightness * 0.25))

  return {
    light: at(lightness + Math.min(0.14, lightness * 0.3, (1 - lightness) * 0.45)),
    base,
    dark,
    // The text is at the edges, where the background is darkest.
    text: contrast(INK, dark) >= contrast(WHITE, dark) ? INK : WHITE,
  }
}

export const isDark = (background: Color) => tonesOf(background).text === WHITE

/** Colors the page. The calendar itself stands in front of it on a see-through canvas. */
export function paintBackground(color: Color) {
  const { light, base, dark, text } = tonesOf(color)
  const { style } = document.documentElement
  style.setProperty('--background-light', light)
  style.setProperty('--background', base)
  style.setProperty('--background-dark', dark)
  style.setProperty('--on-background', text)

  // The bar of the browser above the page.
  document.querySelector('meta[name="theme-color"]')?.setAttribute('content', base)
}
