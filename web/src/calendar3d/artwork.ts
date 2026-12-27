import type { Box } from './format.ts'

/**
 * The picture on each page: one hill and one tree through twelve months. Everything is drawn with code,
 * so there are no image files to load.
 */
interface Season {
  sky: [top: string, horizon: string]
  sun: string
  hills: [far: string, near: string]
  ground: string
  leaves: string[]
  /** How many of the branches carry leaves. */
  density: number
  /** Colour of the month name on this sky. */
  ink: string
}

const INK = '#17181c'

const SEASONS: Season[] = [
  { sky: ['#7ea9c8', '#dfeaef'], sun: '#fff4d6', hills: ['#b4ccdb', '#d9e5ec'], ground: '#f7fafb', leaves: [], density: 0, ink: INK },
  { sky: ['#8aa7cf', '#efe2e8'], sun: '#ffeec2', hills: ['#b0bdd7', '#d3d9e7'], ground: '#f0f3f7', leaves: [], density: 0, ink: INK },
  { sky: ['#8cc4d2', '#f2f1d8'], sun: '#ffe28a', hills: ['#a7c8b6', '#92bb89'], ground: '#9fc57c', leaves: ['#f7c3d0', '#ffdfe7', '#fbd3dc'], density: 0.5, ink: INK },
  { sky: ['#7cc6e4', '#feefdf'], sun: '#ffd968', hills: ['#a0cdb0', '#7dbf79'], ground: '#78b95d', leaves: ['#f39db6', '#fac6d4', '#fff0f3'], density: 1, ink: INK },
  { sky: ['#69c0e0', '#fdf4d2'], sun: '#ffd23f', hills: ['#90c8a2', '#5fae68'], ground: '#55a449', leaves: ['#7cc455', '#a5d86a', '#55a94c'], density: 1, ink: INK },
  { sky: ['#49b0de', '#fff1c0'], sun: '#ffc928', hills: ['#7abd9c', '#4a9d64'], ground: '#3f8f46', leaves: ['#3f9147', '#62ad4c', '#2f7a42'], density: 1, ink: INK },
  { sky: ['#37a1da', '#ffeaa8'], sun: '#ffbe1a', hills: ['#84bc90', '#c6be5c'], ground: '#e8c44c', leaves: ['#2f7a41', '#4b9440', '#256b3a'], density: 1, ink: INK },
  { sky: ['#46a3d0', '#ffe09e'], sun: '#ffb31c', hills: ['#98b681', '#d4b150'], ground: '#e0ab3c', leaves: ['#3b7c3c', '#5d8f38', '#2b6a38'], density: 1, ink: INK },
  { sky: ['#74aec5', '#fcdeb2'], sun: '#ff9f2e', hills: ['#a6ab7f', '#c69b4c'], ground: '#ca8d3c', leaves: ['#dfae33', '#bf8f2b', '#93943a'], density: 0.95, ink: INK },
  { sky: ['#dd9c79', '#fce5c6'], sun: '#f5792f', hills: ['#b2816b', '#a7633e'], ground: '#9b5432', leaves: ['#e2672a', '#f29b3c', '#c4421f'], density: 0.85, ink: INK },
  { sky: ['#8791aa', '#e8dbd4'], sun: '#f2b07a', hills: ['#8d8591', '#7a6a69'], ground: '#6a5851', leaves: ['#a8562c', '#cb813b'], density: 0.15, ink: INK },
  { sky: ['#1d3360', '#87a6c9'], sun: '#f9efc9', hills: ['#5a7aa4', '#a5bdd6'], ground: '#eff4f9', leaves: [], density: 0, ink: '#ffffff' },
]

const APRIL = 3
const DECEMBER = 11
const FALLING_LEAVES = [APRIL, 9, 10]

export const inkOf = (monthOfYear: number) => season(monthOfYear).ink

const season = (monthOfYear: number) => SEASONS[monthOfYear] as Season
const isWinter = (monthOfYear: number) => monthOfYear < 2 || monthOfYear === DECEMBER

type Random = () => number

/** Mulberry32. The same seed always gives the same tree. */
function seededRandom(seed: number): Random {
  let state = seed
  return () => {
    state = (state + 0x6d2b79f5) | 0
    let mixed = Math.imul(state ^ (state >>> 15), 1 | state)
    mixed = (mixed + Math.imul(mixed ^ (mixed >>> 7), 61 | mixed)) ^ mixed
    return ((mixed ^ (mixed >>> 14)) >>> 0) / 4294967296
  }
}

export function drawArtwork(c: CanvasRenderingContext2D, { x, y, width, height }: Box, monthOfYear: number) {
  const { sky, sun, hills, ground } = season(monthOfYear)
  const random = seededRandom(11)

  c.save()
  c.beginPath()
  c.rect(x, y, width, height)
  c.clip()
  c.translate(x, y)

  const gradient = c.createLinearGradient(0, 0, 0, height * 0.7)
  gradient.addColorStop(0, sky[0])
  gradient.addColorStop(1, sky[1])
  c.fillStyle = gradient
  c.fillRect(0, 0, width, height)

  drawSun(c, width, height, sun, monthOfYear)
  drawHill(c, width, height, { base: 0.635, swing: 38, length: 150, phase: 1.1, colour: hills[0] })
  drawHill(c, width, height, { base: 0.7, swing: 44, length: 210, phase: 3.4, colour: hills[1] })
  drawGround(c, width, height, ground)
  drawTree(c, width, height, monthOfYear, random)

  if (FALLING_LEAVES.includes(monthOfYear)) {
    drawFallenLeaves(c, width, height, season(monthOfYear).leaves, random)
  }

  if (isWinter(monthOfYear)) {
    drawSnowfall(c, width, height, random)
  }

  c.restore()
}

function disc(c: CanvasRenderingContext2D, x: number, y: number, radius: number) {
  c.beginPath()
  c.arc(x, y, radius, 0, Math.PI * 2)
  c.fill()
}

function drawSun(c: CanvasRenderingContext2D, width: number, height: number, colour: string, monthOfYear: number) {
  // Highest in June, lowest in December.
  const climb = (1 - Math.cos(((monthOfYear + 0.35) / 12) * Math.PI * 2)) / 2
  c.fillStyle = colour
  disc(c, width * 0.27, height * (0.6 - 0.255 * climb), Math.min(width, height) * 0.15)
}

interface Hill {
  base: number
  swing: number
  length: number
  phase: number
  colour: string
}

function drawHill(c: CanvasRenderingContext2D, width: number, height: number, { base, swing, length, phase, colour }: Hill) {
  c.fillStyle = colour
  c.beginPath()
  c.moveTo(0, height)
  for (let x = 0; x <= width; x += 6) {
    c.lineTo(x, height * base + Math.sin(x / length + phase) * swing + Math.sin((x / length) * 2.3 + phase * 2) * swing * 0.3)
  }
  c.lineTo(width, height)
  c.fill()
}

function drawGround(c: CanvasRenderingContext2D, width: number, height: number, colour: string) {
  c.fillStyle = colour
  c.beginPath()
  c.moveTo(0, height)
  c.lineTo(0, height * 0.84)
  c.bezierCurveTo(width * 0.3, height * 0.8, width * 0.45, height * 0.745, width * 0.66, height * 0.745)
  c.bezierCurveTo(width * 0.85, height * 0.745, width * 0.95, height * 0.79, width, height * 0.8)
  c.lineTo(width, height)
  c.fill()
}

/** The tree keeps its shape all year. Only its leaves change. */
function drawTree(c: CanvasRenderingContext2D, width: number, height: number, monthOfYear: number, random: Random) {
  const { leaves, density } = season(monthOfYear)
  const winter = isWinter(monthOfYear)
  const tips: [x: number, y: number][] = []
  const snow: { from: [number, number]; to: [number, number]; thickness: number }[] = []

  const branch = (x: number, y: number, angle: number, length: number, thickness: number, generation: number) => {
    const endX = x + Math.cos(angle) * length
    const endY = y + Math.sin(angle) * length

    c.strokeStyle = winter ? '#3a3f4b' : '#4b3a33'
    c.lineWidth = thickness
    c.beginPath()
    c.moveTo(x, y)
    c.lineTo(endX, endY)
    c.stroke()

    // Snow stays on branches that are not too steep.
    if (winter && thickness < 24 && Math.abs(Math.cos(angle)) > 0.35) {
      const lift = thickness * 0.42
      snow.push({ from: [x, y - lift], to: [endX, endY - lift], thickness: Math.max(2, thickness * 0.4) })
    }

    if (generation < 3) {
      tips.push([endX, endY])
    }

    if (generation === 0) {
      return
    }

    const children = generation > 4 ? 3 : 2
    for (let i = 0; i < children; i++) {
      const spread = (i - (children - 1) / 2) * (0.62 + random() * 0.22) + (random() - 0.5) * 0.28
      branch(endX, endY, angle + spread, length * (0.7 + random() * 0.13), thickness * 0.62, generation - 1)
    }
  }

  c.lineCap = 'round'
  branch(width * 0.66, height * 0.755, -Math.PI / 2 - 0.03, height * 0.115, Math.min(40, height * 0.04), 6)

  c.strokeStyle = '#ffffff'
  for (const { from, to, thickness } of snow) {
    c.lineWidth = thickness
    c.beginPath()
    c.moveTo(...from)
    c.lineTo(...to)
    c.stroke()
  }

  const size = Math.min(1, height / 1100)
  for (const [x, y] of leaves.length > 0 ? tips : []) {
    if (random() < density) {
      c.fillStyle = leaves[Math.floor(random() * leaves.length)] as string
      disc(c, x + (random() - 0.5) * 26 * size, y + (random() - 0.5) * 26 * size, (12 + random() * 20) * size)
    }
  }
}

function drawFallenLeaves(c: CanvasRenderingContext2D, width: number, height: number, colours: string[], random: Random) {
  for (let i = 0; i < 70; i++) {
    c.fillStyle = colours[i % colours.length] as string
    c.beginPath()
    c.ellipse(width * (0.36 + random() * 0.6), height * (0.775 + random() * 0.1), 9, 5, random() * 3, 0, Math.PI * 2)
    c.fill()
  }
}

function drawSnowfall(c: CanvasRenderingContext2D, width: number, height: number, random: Random) {
  c.fillStyle = '#ffffffd9'
  for (let i = 0; i < 120; i++) {
    disc(c, random() * width, random() * height * 0.8, 2.5 + random() * 5)
  }
}
