import { describe, expect, it } from 'vitest'
import { BACKGROUNDS, DEFAULT_BACKGROUND, isDark, tonesOf } from './background.ts'
import { contrast, fromHsl, isColor, toHsl } from './color.ts'
import { read } from './preferences.ts'

describe('colors', () => {
  it.each(['#000000', '#ffffff', '#808080', '#74bbdc', '#c92f27', '#26365c', '#00ff00', '#ff00ff'])('%s survives the way to HSL and back', (color) => {
    expect(fromHsl(toHsl(color))).toBe(color)
  })

  it('measures contrast like the web standard', () => {
    expect(contrast('#000000', '#ffffff')).toBeCloseTo(21)
    expect(contrast('#777777', '#ffffff')).toBeCloseTo(4.48, 2)
    expect(contrast('#ffffff', '#ffffff')).toBe(1)
  })
})

describe('the background', () => {
  it('starts with a color one can choose again', () => {
    expect(BACKGROUNDS.map(([color]) => color)).toContain(DEFAULT_BACKGROUND)
  })

  it.each(BACKGROUNDS)('%s (%s) keeps the text on it readable', (color) => {
    const { light, dark, text } = tonesOf(color)
    expect(contrast(text, dark)).toBeGreaterThan(4.5)
    expect(contrast(text, light)).toBeGreaterThan(4.5)
  })

  it('keeps text readable at the edges for any color of the palette', () => {
    for (let hue = 0; hue < 360; hue += 30) {
      for (let lightness = 0; lightness <= 1; lightness += 0.1) {
        const { dark, text } = tonesOf(fromHsl({ hue, saturation: 0.7, lightness }))
        expect(contrast(text, dark), `hue ${hue}, lightness ${lightness}`).toBeGreaterThan(4)
      }
    }
  })

  it('is dark at night only', () => {
    expect(BACKGROUNDS.filter(([color]) => isDark(color)).map(([, name]) => name)).toEqual(['Gece'])
  })

  it('stays inside the possible colors for black and white', () => {
    expect(Object.values(tonesOf('#000000')).every(isColor)).toBe(true)
    expect(Object.values(tonesOf('#ffffff')).every(isColor)).toBe(true)
  })
})

describe('saved preferences', () => {
  it('has a sky and a sound for somebody who never chose anything', () => {
    expect(read(null)).toEqual({ background: DEFAULT_BACKGROUND, hasSound: true })
  })

  it('remembers a choice', () => {
    expect(read('{"background":"#26365c","hasSound":false}')).toEqual({ background: '#26365c', hasSound: false })
  })

  it.each(['', '{', '[]', '7', '"text"', '{"background":"red; }","hasSound":"no"}', '{"background":7}'])('does not trust %s', (text) => {
    expect(read(text)).toEqual({ background: DEFAULT_BACKGROUND, hasSound: true })
  })
})
