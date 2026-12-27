import * as THREE from 'three'
import { RoomEnvironment } from 'three/addons/environments/RoomEnvironment.js'
import { monthOf, type IsoDate, type Month } from '../calendar/dates.ts'
import type { MonthPage } from '../calendar/monthPage.ts'
import { cellOf, PIXELS_PER_UNIT, shrink, sidesOf, targetAt, type Box, type PageFormat, type Target } from './format.ts'
import { PageTextures } from './pageTextures.ts'
import { HOLE_DEPTH, RING_CENTRE, RING_RADIUS, Sheet } from './paper.ts'

export interface DeskCalendarOptions {
  format: PageFormat
  month: Month
  today: IsoDate
  /** The color of the wall and the desk, which also tints the shadows. */
  background: string
  /** Turns pages without an animation and keeps the camera still. */
  reducedMotion: boolean
  /** Called when a page begins to turn. Without an animation the duration is 0. */
  onPageTurn(duration: number): void
}

export interface Insets {
  top: number
  right: number
  bottom: number
  left: number
}

/** How far the front and the back of the stand lean, in radians. */
const LEAN = 0.3
const BOARD = '#c92f27'
const INK = '#17181c'

const TURN_MS = 1500
const FAST_TURN_MS = 620
const INTRO_MS = 1700

/** The first thing to see is a page that turns, so nobody has to be told that they do. */
const FIRST_TURN_MS = 750

/** While a day is open, the calendar comes this much closer and leans this far towards the day. */
const CLOSE_UP = 1.17
const LEAN_TO_DAY = 0.3

/**
 * The pixels above and below the calendar that it leaves free: for the menu and a line of text, or on an upright
 * phone for the name and the menu. When it comes closer, it keeps a little more distance from what is above it.
 */
const ABOVE = 62
const ABOVE_CLOSE_UP = 74
const BELOW = 104
const BELOW_ON_PHONE = 72

/** How much higher than its paper the calendar is, with the rings and the board. */
const WITH_STAND = { wide: 1.142, tall: 1.092 }

/** A picture that takes longer than this many milliseconds is slow enough to see, so it gets fewer pixels. */
const SLOW_FRAME = 45
const FRAMES_TO_JUDGE = 12
const FEWEST_PIXELS = 0.5

/** The corner of the front page is always rolled up a little, and more under the pointer. */
const CURL_AT_REST = 0.3
const CURL_ON_HOVER = 0.47

const clamp01 = (value: number) => Math.min(1, Math.max(0, value))
const lerp = (from: number, to: number, t: number) => from + (to - from) * t
const smooth = (t: number) => t * t * (3 - 2 * t)

/** Moves a value towards its target at the same speed on slow and fast screens. */
const approach = (value: number, target: number, rate: number, seconds: number) => {
  const next = lerp(target, value, Math.exp(-rate * seconds))
  return Math.abs(next - target) < 0.0005 ? target : next
}

/**
 * A spiral-bound calendar on a desk. It draws only while something moves, so it costs nothing at rest.
 */
export class DeskCalendar {
  private readonly renderer: THREE.WebGLRenderer
  private readonly scene = new THREE.Scene()
  private readonly camera = new THREE.PerspectiveCamera(30, 1, 0.1, 60)
  private readonly textures: PageTextures
  private readonly format: PageFormat
  private readonly reducedMotion: boolean
  private readonly onPageTurn: (duration: number) => void

  private readonly sheets: Sheet[]
  /** Where the front page would be if it were flat. Used to find what the pointer is on. */
  private readonly pagePlane: THREE.Mesh
  private readonly hoverMark = createMark(0.07, 0.004)
  private readonly selectionMark = createMark(0.13, 0.005)
  /** Four lines around the day that the keyboard is on. */
  private readonly focusFrame = [0, 1, 2, 3].map(() => createMark(1, 0.006))
  private readonly shadow = new THREE.ShadowMaterial({ opacity: 0.34 })
  private readonly sky = new THREE.HemisphereLight('#ffffff', '#ffffff', 1.55)
  /** The upper end of the rings, the highest point of the calendar. */
  private readonly top = new THREE.Vector3()

  private size = { width: 1, height: 1, insets: { top: 0, right: 0, bottom: 0, left: 0 } }
  private readonly pixelRatio = Math.min(window.devicePixelRatio, 2)
  /** The pixel ratio while something moves. Lower than the other one on a slow device. */
  private movingPixelRatio = this.pixelRatio
  private frameTimes: number[] = []

  /** The month in front. Between two whole numbers a page is turning. */
  private position: Month
  private target: Month
  private turn: { from: number; to: number; start: number; duration: number } | null = null
  private pagesAreStale = true

  private hovered: Target = { kind: 'page' }
  private focused: IsoDate | null = null
  private selected: IsoDate | null = null
  private pointer = { x: 0, y: 0 }
  private sway = { x: 0, y: 0 }
  private curl = 0
  private panel = { width: 0, target: 0 }
  /** How close the calendar has come, from 0 to 1, and where the open day is, from -0.5 (left) to 0.5 (right). */
  private closeUp = { amount: 0, day: 0 }

  private startedAt: number | null = null
  private age = 0
  private lastFrame = 0
  private request = 0

  /** Throws if the browser cannot draw in three dimensions. */
  constructor(container: HTMLElement, { format, month, today, background, reducedMotion, onPageTurn }: DeskCalendarOptions) {
    this.format = format
    this.reducedMotion = reducedMotion
    this.onPageTurn = onPageTurn
    this.target = month
    this.position = reducedMotion ? month : month - 1

    this.renderer = new THREE.WebGLRenderer({ antialias: true, alpha: true })
    this.renderer.domElement.addEventListener('webglcontextrestored', this.invalidate)
    container.append(this.renderer.domElement)
    this.renderer.setPixelRatio(this.pixelRatio)
    this.renderer.setClearColor(0x000000, 0)
    this.renderer.shadowMap.enabled = true
    this.renderer.shadowMap.type = THREE.PCFShadowMap
    this.textures = new PageTextures(format, this.renderer.capabilities.getMaxAnisotropy(), today)

    const paper = { width: format.width / PIXELS_PER_UNIT, height: format.height / PIXELS_PER_UNIT }
    const root = this.addStand(paper)
    this.top.copy(root.position).add(new THREE.Vector3(paper.width / 2, RING_CENTRE.y + RING_RADIUS, 0))
    this.addLights(paper)
    this.setBackground(background)

    // When a page has gone over the rings it hangs down at the back, which leans the other way.
    const fullTurn = 2 * Math.PI - 2 * LEAN
    this.sheets = [0, 1, 2].map(() => new Sheet(format, fullTurn))
    root.add(...this.sheets.map((sheet) => sheet.group), this.createRings(paper.width))

    this.pagePlane = new THREE.Mesh(new THREE.PlaneGeometry(paper.width, paper.height))
    this.pagePlane.position.y = HOLE_DEPTH - paper.height / 2
    this.pagePlane.visible = false
    root.add(this.pagePlane, this.hoverMark, this.selectionMark, ...this.focusFrame)
  }

  resize(width: number, height: number, insets: Insets) {
    this.size = { width, height, insets }
    this.renderer.setSize(width, height, false)
    this.camera.aspect = width / height
    this.camera.updateProjectionMatrix()
    this.invalidate()
  }

  setPage(page: MonthPage) {
    this.textures.update(page)
    this.invalidate()
  }

  setToday(today: IsoDate) {
    this.textures.setToday(today)
    this.invalidate()
  }

  /** The shadow is a deeper shade of the background, and a desk that is not too dark throws some of its color back. */
  setBackground(color: string) {
    const { h, s, l } = new THREE.Color(color).getHSL({ h: 0, s: 0, l: 0 }, THREE.SRGBColorSpace)
    this.shadow.color.setHSL(h, Math.min(1, s * 1.25), l / 3, THREE.SRGBColorSpace)
    this.sky.groundColor.setHSL(h, s, Math.max(0.72, lerp(l, 1, 1 / 3)), THREE.SRGBColorSpace)
    this.invalidate()
  }

  turnTo(month: Month) {
    this.target = month
    this.invalidate()
  }

  /** Marks a day on the page and brings the calendar closer, or lets it go back to its place. */
  select(date: IsoDate | null) {
    this.selected = date
    this.invalidate()
  }

  /** Makes room for a panel at the right edge of the window. */
  setPanelWidth(width: number) {
    this.panel.target = width
    this.invalidate()
  }

  /** What lies under a point of the window. Nothing while a page is turning. */
  targetAt(x: number, y: number): Target | null {
    if (this.turn) {
      return null
    }

    const pointer = new THREE.Vector2((x / this.size.width) * 2 - 1, 1 - (y / this.size.height) * 2)
    const ray = new THREE.Raycaster()
    ray.setFromCamera(pointer, this.camera)
    const uv = ray.intersectObject(this.pagePlane, false)[0]?.uv

    return uv ? targetAt(this.format, this.target, uv.x * this.format.width, (1 - uv.y) * this.format.height) : null
  }

  /** The calendar sways a little with the pointer and shows what a click would do. */
  hover(x: number, y: number): Target | null {
    const target = this.targetAt(x, y)
    this.pointer = { x: (x / this.size.width) * 2 - 1, y: (y / this.size.height) * 2 - 1 }
    this.hovered = target ?? { kind: 'page' }
    this.invalidate()
    return target
  }

  leave() {
    this.hovered = { kind: 'page' }
    this.invalidate()
  }

  /** Puts a frame around the day that the Enter key would open. */
  focus(date: IsoDate | null) {
    this.focused = date
    this.invalidate()
  }

  dispose() {
    cancelAnimationFrame(this.request)
    this.textures.dispose()
    this.sheets.forEach((sheet) => sheet.dispose())
    this.scene.traverse((object) => {
      if (object instanceof THREE.Mesh) {
        object.geometry.dispose()
        object.material.dispose()
      }
    })
    this.renderer.dispose()
    this.renderer.forceContextLoss()
    this.renderer.domElement.remove()
  }

  private readonly invalidate = () => {
    this.request ||= requestAnimationFrame((time) => this.frame(time))
  }

  private frame(time: number) {
    this.request = 0
    this.startedAt ??= time
    this.age = time - this.startedAt
    const milliseconds = time - this.lastFrame
    this.lastFrame = time

    const isTurning = this.advanceTurn(time)
    const isSettling = this.settle(Math.min(0.05, milliseconds / 1000))
    const intro = this.reducedMotion ? 0 : (1 - clamp01(this.age / INTRO_MS)) ** 3
    const isMoving = isTurning || isSettling || intro > 0

    this.chooseSharpness(isMoving, milliseconds)
    this.bendPages()
    this.placeMarks()
    this.placeCamera(intro)
    this.renderer.render(this.scene, this.camera)

    if (isMoving) {
      this.invalidate()
    }
  }

  /** Slow devices, like many televisions, get fewer pixels while something moves. At rest every picture is sharp. */
  private chooseSharpness(isMoving: boolean, milliseconds: number) {
    if (!isMoving) {
      this.frameTimes = []
    } else if (this.frameTimes.push(milliseconds) > FRAMES_TO_JUDGE) {
      // The first time belongs to the pause before. Of the others the middle one counts, because new pages take longer.
      const middle = this.frameTimes.slice(1).toSorted((a, b) => a - b)[FRAMES_TO_JUDGE / 2] ?? 0
      this.frameTimes = [0]

      if (middle > SLOW_FRAME) {
        this.movingPixelRatio = Math.max(FEWEST_PIXELS, this.movingPixelRatio / 1.5)
      }
    }

    const wanted = isMoving ? this.movingPixelRatio : this.pixelRatio
    if (this.renderer.getPixelRatio() !== wanted) {
      this.renderer.setPixelRatio(wanted)
    }
  }

  /** Turns one page at a time until the wanted month is in front. Returns whether there is more to do. */
  private advanceTurn(time: number) {
    if (this.reducedMotion || Math.abs(this.target - this.position) > 12) {
      if (this.position !== this.target) {
        this.position = this.target
        this.pagesAreStale = true
        this.onPageTurn(0)
      }

      this.turn = null
      return false
    }

    if (!this.turn && this.position !== this.target && this.age >= FIRST_TURN_MS) {
      const distance = this.target - this.position
      this.turn = {
        from: this.position,
        to: this.position + Math.sign(distance),
        start: time,
        duration: Math.abs(distance) > 1 ? FAST_TURN_MS : TURN_MS,
      }
      this.onPageTurn(this.turn.duration)
    }

    if (this.turn) {
      const { from, to, start, duration } = this.turn
      const progress = clamp01((time - start) / duration)
      this.position = progress < 1 ? lerp(from, to, lerp(progress, smooth(progress), 0.7)) : to
      this.pagesAreStale = true

      if (progress === 1) {
        this.turn = null
        this.hovered = { kind: 'page' }
      }
    }

    return this.turn !== null || this.position !== this.target
  }

  /** Lets everything that follows the pointer or the panel come to rest. Returns whether it still moves. */
  private settle(seconds: number) {
    const curl = this.hovered.kind === 'next' && !this.turn ? 1 : 0
    const amount = this.selected ? 1 : 0
    // On the way back the calendar keeps leaning to where the day was.
    const day = this.selected ? this.columnOf(this.selected) : this.closeUp.day
    const values = () => [this.curl, this.sway.x, this.sway.y, this.panel.width, this.closeUp.amount, this.closeUp.day]
    const before = values()

    if (this.reducedMotion) {
      this.curl = curl
      this.panel.width = this.panel.target
      this.closeUp = { amount, day }
    } else {
      this.curl = approach(this.curl, curl, 10, seconds)
      this.sway.x = approach(this.sway.x, this.pointer.x, 4, seconds)
      this.sway.y = approach(this.sway.y, this.pointer.y, 4, seconds)
      this.panel.width = approach(this.panel.width / 1000, this.panel.target / 1000, 5.5, seconds) * 1000
      this.closeUp.amount = approach(this.closeUp.amount, amount, 5.5, seconds)
      this.closeUp.day = approach(this.closeUp.day, day, 5.5, seconds)
    }

    this.pagesAreStale ||= this.curl !== before[0]
    return values().some((value, i) => value !== before[i])
  }

  /** Where the weekday of a date stands on the page, from -0.5 (left) to 0.5 (right). */
  private columnOf(date: IsoDate) {
    const { x, width } = cellOf(this.format, date, monthOf(date))
    return (x + width / 2) / this.format.width - 0.5
  }

  private bendPages() {
    const front = Math.floor(this.position + 1e-4)
    const turn = clamp01(this.position - front)

    // Asking for the textures every time keeps them up to date and marks them as recently used.
    this.sheets.forEach((sheet, i) => {
      const print = this.textures.of(front + i)
      sheet.print(print.front, print.back)
    })

    if (!this.pagesAreStale) {
      return
    }

    this.pagesAreStale = false
    const visible = (curl: number) => (curl < 0.02 ? 0 : curl)
    const [first, second, third] = this.sheets

    // The corner flattens as the page takes off, and the next one rolls up as the page lands.
    first?.bend({ turn, curl: visible(lerp(CURL_AT_REST, CURL_ON_HOVER, this.curl) * (1 - smooth(clamp01(turn * 4)))), depth: 0 })
    second?.bend({ turn: 0, curl: visible(CURL_AT_REST * smooth(clamp01((turn - 0.72) / 0.28))), depth: 0.004 })
    third?.bend({ turn: 0, curl: 0, depth: 0.008 })
  }

  private placeMarks() {
    const isAtRest = !this.turn && this.position === this.target
    const cell = (date: IsoDate | null) =>
      isAtRest && date !== null && monthOf(date) === this.target ? shrink(cellOf(this.format, date, this.target), 4) : null

    this.place(this.hoverMark, cell(this.hovered.kind === 'day' ? this.hovered.date : null))
    this.place(this.selectionMark, cell(this.selected))

    const focused = cell(this.focused)
    const sides = focused && sidesOf(focused, 7)
    this.focusFrame.forEach((line, i) => this.place(line, sides?.[i] ?? null))
  }

  /** Puts a mark on a part of the page, or takes it away. */
  private place(mark: THREE.Mesh, box: Box | null) {
    mark.visible = box !== null

    if (box) {
      mark.scale.set(box.width / PIXELS_PER_UNIT, box.height / PIXELS_PER_UNIT, 1)
      mark.position.x = (box.x + box.width / 2 - this.format.width / 2) / PIXELS_PER_UNIT
      mark.position.y = HOLE_DEPTH - (box.y + box.height / 2) / PIXELS_PER_UNIT
    }
  }

  private placeCamera(intro: number) {
    const { width, height, insets } = this.size
    const isTall = this.format.name === 'tall'
    const isPhone = isTall && width <= 700
    const isPhoneOnItsSide = height <= 500
    const paper = { width: this.format.width / PIXELS_PER_UNIT, height: this.format.height / PIXELS_PER_UNIT }

    // Far enough away that the paper fits into the part of the window beside the panel.
    const panel = Math.min(this.panel.width, width * 0.6)
    const free = { width: width - panel - insets.left - insets.right, height: height - insets.top - insets.bottom }
    const halfView = Math.tan(THREE.MathUtils.degToRad(this.camera.fov / 2))
    const distanceFor = (length: number, pixels: number) => ((length / pixels) * height) / 2 / halfView
    const fitWidth = distanceFor(paper.width * (isTall ? 1.19 : lerp(1.2, 1.14, clamp01(panel / 420))), free.width)
    const between = free.height - ABOVE - (isPhone ? BELOW_ON_PHONE : BELOW)
    const fitBetween = isPhoneOnItsSide ? 0 : distanceFor(paper.height * WITH_STAND[this.format.name], between)
    const fitHeight = isPhone ? 0 : distanceFor(paper.height * (isTall ? 1.4 : 1.6), free.height)

    const fit = Math.max(fitBetween, fitHeight, fitWidth)
    const { amount, day } = this.closeUp
    const distance = (fit * (1 + intro * 0.5)) / lerp(1, CLOSE_UP, amount)

    // If a phone is higher than necessary, most of the room that is left goes below the calendar.
    const spare = between * (1 - fitBetween / fit)
    const up = isPhone
      ? height / 2 - (insets.top + ABOVE + spare / 4 + (between - spare) / 2)
      : height * (isTall ? 0.022 : 0.04) + (insets.bottom - insets.top) / 2

    // A phone on its side has the menu on the left and a line of text on the right, which is wider.
    const paperWidth = (paper.width / 2 / halfView / distance) * height
    const right = (panel + insets.right - insets.left) / 2 + (isPhoneOnItsSide ? 26 : 0) + paperWidth * day * LEAN_TO_DAY * amount
    this.camera.setViewOffset(width, height, right, up, width, height)

    const yaw = (isTall ? 0.05 : 0.09) + this.sway.x * 0.1 + intro * 0.9
    const pitch = 0.33 - this.sway.y * 0.05 + intro * 0.12
    const centre = new THREE.Vector3(0, paper.height / 2, 0.3)
    this.camera.position
      .set(Math.sin(yaw) * Math.cos(pitch), Math.sin(pitch), Math.cos(yaw) * Math.cos(pitch))
      .multiplyScalar(distance)
      .add(centre)
    this.camera.lookAt(centre)
    this.camera.updateMatrixWorld()

    // In a low window and when it comes closer, the calendar moves down and not into the menu.
    const corners = [-1, 1].map((side) => this.top.clone().setX(this.top.x * side).project(this.camera).y)
    const top = ((1 - Math.max(...corners)) / 2) * height
    const down = lerp(isPhoneOnItsSide ? 0 : ABOVE, ABOVE_CLOSE_UP, amount) + insets.top - top

    if (down > 0) {
      this.camera.setViewOffset(width, height, right, up - down, width, height)
    }
  }

  /** The red cardboard stand. Returns the group that carries the pages; its origin is where the holes are. */
  private addStand(paper: { width: number; height: number }) {
    const width = paper.width + 0.12
    const height = paper.height + 0.1
    const ringsAt = {
      y: (height - 0.03) * Math.cos(LEAN) + 0.016,
      z: RING_CENTRE.y * Math.sin(LEAN) - RING_CENTRE.z * Math.cos(LEAN),
    }

    const root = new THREE.Group()
    root.position.set(0, ringsAt.y, ringsAt.z)
    root.rotation.x = -LEAN

    const front = createBox(width, height, 0.03, BOARD)
    front.position.set(0, -height / 2 + 0.03, -0.04)
    root.add(front)

    // The pages of the months to come, as one block.
    const stack = createBox(paper.width - 0.012, paper.height - 0.09, 0.012, '#ecece8')
    stack.position.set(0, -(paper.height - 0.09) / 2 - 0.03, -0.016)
    root.add(stack)

    const back = new THREE.Group()
    back.position.set(0, ringsAt.y, -ringsAt.z)
    back.rotation.x = LEAN
    const backBoard = createBox(width, height, 0.03, BOARD)
    backBoard.position.set(0, -height / 2 + 0.03, 0.04)
    back.add(backBoard)

    const foot = createBox(width, 0.03, 2 * height * Math.sin(LEAN) - 0.02, BOARD)
    foot.position.y = 0.015

    this.scene.add(root, back, foot)
    return root
  }

  /** Two thin wires for each hole. */
  private createRings(width: number) {
    const generator = new THREE.PMREMGenerator(this.renderer)
    const reflections = generator.fromScene(new RoomEnvironment(), 0.04).texture
    generator.dispose()

    const count = this.format.rings * 2
    const rings = new THREE.InstancedMesh(
      new THREE.TorusGeometry(RING_RADIUS, 0.0066, 10, 32),
      new THREE.MeshStandardMaterial({ color: '#dfe3e6', metalness: 1, roughness: 0.25, envMap: reflections, envMapIntensity: 1.1 }),
      count,
    )

    const ring = new THREE.Object3D()
    ring.rotation.y = Math.PI / 2
    for (let i = 0; i < count; i++) {
      const hole = Math.floor(i / 2) + 0.5
      ring.position.set((width * hole) / this.format.rings - width / 2 + (i % 2 ? 0.0125 : -0.0125), RING_CENTRE.y, RING_CENTRE.z)
      ring.updateMatrix()
      rings.setMatrixAt(i, ring.matrix)
    }

    rings.castShadow = true
    return rings
  }

  private addLights(paper: { width: number; height: number }) {
    const floor = new THREE.Mesh(new THREE.PlaneGeometry(40, 40), this.shadow)
    floor.rotation.x = -Math.PI / 2
    floor.receiveShadow = true

    const sun = new THREE.DirectionalLight('#fffaf0', 2.35)
    sun.position.set(-3.4, 5.4, 4.6)
    sun.target.position.set(0, 0.9, 0)
    sun.castShadow = true
    sun.shadow.mapSize.set(2048, 2048)
    sun.shadow.bias = -0.0006
    sun.shadow.normalBias = 0.012
    sun.shadow.radius = 5

    const reach = Math.max(paper.width, paper.height) + 0.1
    Object.assign(sun.shadow.camera, { left: -reach, right: reach, top: reach, bottom: -reach, near: 1, far: 14 })

    this.scene.add(floor, sun, sun.target, this.sky)
  }
}

function createBox(width: number, height: number, depth: number, color: string) {
  const box = new THREE.Mesh(new THREE.BoxGeometry(width, height, depth), new THREE.MeshStandardMaterial({ color, roughness: 0.8 }))
  box.castShadow = box.receiveShadow = true
  return box
}

/** A see-through rectangle that lies on a day of the front page. */
function createMark(opacity: number, height: number) {
  const mark = new THREE.Mesh(
    new THREE.PlaneGeometry(1, 1),
    new THREE.MeshBasicMaterial({ color: INK, transparent: true, opacity, depthWrite: false }),
  )
  mark.position.z = height
  return mark
}
