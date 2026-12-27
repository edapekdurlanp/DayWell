import * as THREE from 'three'
import { PIXELS_PER_UNIT, type PageFormat } from './format.ts'

/** Radius of the wire rings and the angle at which the paper leaves them. */
export const RING_RADIUS = 0.064
const LEAVE_ANGLE = 0.62

/** The rings go through the paper this far below its upper edge. */
export const HOLE_DEPTH = 0.05

const COLUMNS = 60
const ROWS = 50

/** The free edge moves first and the right corner a little earlier than the left one. */
const EDGE_LEAD = 0.2
const CORNER_LEAD = 0.07

/** The corner rolls up around an invisible pipe that lies across it at this angle. */
const CURL_ANGLE = 0.62
const CURL_RADIUS = 0.27

const clamp01 = (value: number) => Math.min(1, Math.max(0, value))
const smooth = (t: number) => t * t * (3 - 2 * t)

export interface Pose {
  /** 0 lies in front, 1 hangs at the back. */
  turn: number
  /** How far the lower right corner is rolled up. */
  curl: number
  /** Distance behind the front page, so that pages do not touch. */
  depth: number
}

/**
 * A sheet of paper that can bend but not stretch. It is computed column by column: walk down the paper in small
 * steps, look up the angle at that point and take the next step in that direction.
 */
export class Sheet {
  readonly group = new THREE.Group()

  private readonly geometry: THREE.PlaneGeometry
  private readonly front = new THREE.MeshStandardMaterial({ roughness: 0.95, alphaTest: 0.5, shadowSide: THREE.DoubleSide })
  private readonly back = new THREE.MeshStandardMaterial({
    roughness: 0.95, alphaTest: 0.5, shadowSide: THREE.DoubleSide, side: THREE.BackSide,
  })
  private readonly width: number
  private readonly height: number
  /** Angle of the paper when it hangs at the back. */
  private readonly fullTurn: number

  constructor(format: PageFormat, fullTurn: number) {
    this.width = format.width / PIXELS_PER_UNIT
    this.height = format.height / PIXELS_PER_UNIT
    this.fullTurn = fullTurn
    this.geometry = new THREE.PlaneGeometry(this.width, this.height, COLUMNS, ROWS)

    for (const material of [this.front, this.back]) {
      const mesh = new THREE.Mesh(this.geometry, material)
      mesh.receiveShadow = true
      mesh.castShadow = material === this.front
      // The shape changes all the time, so the bounding box three.js remembers would be wrong.
      mesh.frustumCulled = false
      this.group.add(mesh)
    }
  }

  print(front: THREE.Texture, back: THREE.Texture) {
    if (this.front.map !== front) {
      this.front.needsUpdate = this.back.needsUpdate = this.front.map === null
      this.front.map = front
      this.back.map = back
    }
  }

  bend({ turn, curl, depth }: Pose) {
    const positions = this.geometry.attributes.position as THREE.BufferAttribute
    const lead = EDGE_LEAD + CORNER_LEAD
    const time = turn * (1 + lead)
    const step = this.height / ROWS
    const lowest = this.height - HOLE_DEPTH

    for (let column = 0; column <= COLUMNS; column++) {
      const across = column / COLUMNS
      const flatX = (across - 0.5) * this.width

      // Progress of a point that lies `down` (0..1) of the way to the free edge.
      const progress = (down: number) => smooth(clamp01(time - lead + (EDGE_LEAD + CORNER_LEAD * across) * down))
      const angleAt = (distance: number) => this.fullTurn * progress(Math.max(0, distance) / this.height)

      // The holes slide along the rings.
      const atRing = progress(0)
      const ring = LEAVE_ANGLE + (this.fullTurn - 2 * LEAVE_ANGLE) * atRing
      const start = this.fullTurn * atRing
      let y = RING_RADIUS * (Math.cos(LEAVE_ANGLE) - Math.cos(ring)) + Math.cos(start) * HOLE_DEPTH
      let z = RING_RADIUS * (Math.sin(ring) - Math.sin(LEAVE_ANGLE)) - Math.sin(start) * HOLE_DEPTH - depth * (1 - atRing)

      for (let row = 0; row <= ROWS; row++) {
        const distance = row * step - HOLE_DEPTH
        const point = this.rollCorner(flatX, distance, lowest, curl, angleAt(distance))
        positions.setXYZ(row * (COLUMNS + 1) + column, flatX + point.x, y + point.y, z + point.z)

        const angle = angleAt(distance + step / 2)
        y -= Math.cos(angle) * step
        z += Math.sin(angle) * step
      }
    }

    positions.needsUpdate = true
    this.geometry.computeVertexNormals()
  }

  /** How far a point leaves the sheet because the corner is rolled up. */
  private rollCorner(x: number, distance: number, lowest: number, curl: number, angle: number) {
    const beyondFold = curl > 0
      ? (x - this.width / 2) * Math.cos(CURL_ANGLE) + (distance - lowest) * Math.sin(CURL_ANGLE) + curl
      : 0

    if (beyondFold <= 0) {
      return { x: 0, y: 0, z: 0 }
    }

    const around = beyondFold / CURL_RADIUS
    const along = CURL_RADIUS * Math.sin(around) - beyondFold
    const lift = CURL_RADIUS * (1 - Math.cos(around))
    const down = along * Math.sin(CURL_ANGLE)

    return {
      x: along * Math.cos(CURL_ANGLE),
      y: -Math.cos(angle) * down + Math.sin(angle) * lift,
      z: Math.sin(angle) * down + Math.cos(angle) * lift,
    }
  }

  dispose() {
    this.geometry.dispose()
    this.front.dispose()
    this.back.dispose()
  }
}

/** Centre of the rings, seen from the holes of a page that lies in front. */
export const RING_CENTRE = { y: RING_RADIUS * Math.cos(LEAVE_ANGLE), z: -RING_RADIUS * Math.sin(LEAVE_ANGLE) }
