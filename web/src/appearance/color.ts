/** Colors are written as #rrggbb, the way <input type="color"> does it. */
export type Color = string

interface Hsl {
  hue: number
  saturation: number
  lightness: number
}

export const isColor = (text: unknown): text is Color => typeof text === 'string' && /^#[0-9a-f]{6}$/i.test(text)

const channels = (color: Color) => [1, 3, 5].map((at) => parseInt(color.slice(at, at + 2), 16) / 255) as [number, number, number]

export function toHsl(color: Color): Hsl {
  const [red, green, blue] = channels(color)
  const [low, high] = [Math.min(red, green, blue), Math.max(red, green, blue)]
  const range = high - low
  const lightness = (low + high) / 2

  if (range === 0) {
    return { hue: 0, saturation: 0, lightness }
  }

  const sixth = high === red ? ((green - blue) / range + 6) % 6 : high === green ? (blue - red) / range + 2 : (red - green) / range + 4
  return { hue: sixth * 60, saturation: range / (1 - Math.abs(2 * lightness - 1)), lightness }
}

export function fromHsl({ hue, saturation, lightness }: Hsl): Color {
  const reach = saturation * Math.min(lightness, 1 - lightness)
  const channel = (offset: number) => {
    const twelfth = (offset + hue / 30) % 12
    const value = lightness - reach * Math.max(-1, Math.min(twelfth - 3, 9 - twelfth, 1))
    return Math.round(value * 255).toString(16).padStart(2, '0')
  }

  return `#${channel(0)}${channel(8)}${channel(4)}`
}

/** How bright a color looks, from 0 to 1. https://www.w3.org/TR/WCAG22/#dfn-relative-luminance */
function luminance(color: Color) {
  const [red, green, blue] = channels(color).map((value) => (value <= 0.04045 ? value / 12.92 : ((value + 0.055) / 1.055) ** 2.4))
  return 0.2126 * (red ?? 0) + 0.7152 * (green ?? 0) + 0.0722 * (blue ?? 0)
}

/** From 1 (the same) to 21 (black on white). Text needs at least 4.5. */
export function contrast(a: Color, b: Color) {
  const [dark, light] = [luminance(a), luminance(b)].toSorted((x, y) => x - y) as [number, number]
  return (light + 0.05) / (dark + 0.05)
}
