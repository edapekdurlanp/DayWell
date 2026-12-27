import * as THREE from 'three'
import type { IsoDate, Month } from '../calendar/dates.ts'
import { monthPage, type MonthPage } from '../calendar/monthPage.ts'
import { drawPage } from './drawPage.ts'
import type { PageFormat } from './format.ts'

interface Print {
  front: THREE.CanvasTexture
  back: THREE.CanvasTexture
}

/** A page takes about 13 MB of graphics memory, so only the ones around the current month are kept. */
const KEPT = 6

/** Draws pages when they are first seen and again when their content changes. */
export class PageTextures {
  private readonly prints = new Map<Month, Print>()
  private readonly contents = new Map<Month, MonthPage>()
  private readonly format: PageFormat
  private readonly anisotropy: number
  private today: IsoDate

  constructor(format: PageFormat, anisotropy: number, today: IsoDate) {
    this.format = format
    this.anisotropy = anisotropy
    this.today = today
  }

  of(month: Month): Print {
    const existing = this.prints.get(month)
    const print = existing ?? this.create(month)

    // The most recently used page is the last one in the map.
    this.prints.delete(month)
    this.prints.set(month, print)

    if (!existing && this.prints.size > KEPT) {
      const [oldest] = this.prints.keys()
      this.drop(oldest as Month)
    }

    return print
  }

  update(page: MonthPage) {
    // Drawing a page takes a moment, so it is only done if something on it has changed.
    if (JSON.stringify(page) !== JSON.stringify(this.contents.get(page.month) ?? monthPage(page.month))) {
      this.contents.set(page.month, page)
      this.redraw(page.month)
    }
  }

  setToday(today: IsoDate) {
    if (today !== this.today) {
      this.today = today
      this.prints.forEach((_, month) => this.redraw(month))
    }
  }

  dispose() {
    this.prints.forEach((_, month) => this.drop(month))
  }

  private create(month: Month): Print {
    const front = this.canvas(1)
    const back = this.canvas(4)
    const print = { front: this.texture(front), back: this.texture(back) }
    this.draw(month, print)
    return print
  }

  private redraw(month: Month) {
    const print = this.prints.get(month)

    if (print) {
      this.draw(month, print)
      print.front.needsUpdate = print.back.needsUpdate = true
    }
  }

  private draw(month: Month, { front, back }: Print) {
    const paper = context(front)
    drawPage(paper, this.format, this.contents.get(month) ?? monthPage(month), this.today)

    // The print shines through on the back, very faintly.
    const { width, height } = back.image
    const reverse = context(back)
    reverse.globalCompositeOperation = 'source-over'
    reverse.globalAlpha = 1
    reverse.fillStyle = '#e2e3df'
    reverse.fillRect(0, 0, width, height)
    reverse.globalAlpha = 0.08
    reverse.drawImage(front.image, 0, 0, width, height)
    reverse.globalAlpha = 1
    reverse.globalCompositeOperation = 'destination-in'
    reverse.drawImage(front.image, 0, 0, width, height)
  }

  private canvas(shrink: number) {
    const canvas = document.createElement('canvas')
    canvas.width = Math.round(this.format.width / shrink)
    canvas.height = Math.round(this.format.height / shrink)
    return canvas
  }

  private texture(canvas: HTMLCanvasElement) {
    const texture = new THREE.CanvasTexture(canvas)
    texture.colorSpace = THREE.SRGBColorSpace
    texture.anisotropy = this.anisotropy
    return texture
  }

  private drop(month: Month) {
    const print = this.prints.get(month)
    print?.front.dispose()
    print?.back.dispose()
    this.prints.delete(month)
  }
}

const context = (texture: THREE.CanvasTexture) =>
  (texture.image as HTMLCanvasElement).getContext('2d') as CanvasRenderingContext2D
