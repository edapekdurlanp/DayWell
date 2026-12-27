import { preferences } from '../appearance/preferences.ts'
import flick from './page-flick.mp3'
import turnA from './page-turn-1.mp3'
import turnB from './page-turn-2.mp3'

/** Real paper, recorded by Voltiment555 (CC0): https://opengameart.org/content/book-flip-sounds */
const FILES = [turnA, turnB, flick]

/** A page that takes its time also sounds slower. It rustles in the air and lands at the back when the animation does. */
const SLOW = { rate: 0.78, delay: 0.42 }
const FAST = { rate: 1, delay: 0.16 }

/** A sound that comes later than this no longer belongs to what is on the screen. */
const LATEST = 0.3

const VOLUME = 0.75

interface Player {
  context: AudioContext
  recordings: Promise<AudioBuffer[]>
}

let player: Player | null = null
let turns = 0

/**
 * Browsers play nothing before the visitor has clicked or pressed a key. That is also early enough to load the
 * recordings, so a visitor who only looks does not download them.
 */
function start() {
  if (player || typeof AudioContext === 'undefined') {
    return
  }

  const context = new AudioContext()
  const load = async (file: string) => context.decodeAudioData(await (await fetch(file)).arrayBuffer())
  player = { context, recordings: Promise.all(FILES.map(load)) }

  // Without its sound the calendar still works, so nobody has to hear about it.
  player.recordings.catch(() => undefined)
}

export function allowSound() {
  // "pointerup" and not "pointerdown", because only the end of a touch counts as an action of the visitor.
  const events = ['pointerup', 'keydown'] as const
  events.forEach((event) => window.addEventListener(event, start, { once: true, capture: true }))
}

/** @param duration How long the page takes to turn, in milliseconds. */
export async function playPageTurn(duration: number) {
  if (!player || !preferences().hasSound) {
    return
  }

  const { context, recordings } = player
  const isFast = duration < 1000
  const { rate, delay } = isFast ? FAST : SLOW
  const wanted = context.currentTime + (duration > 0 ? delay : 0)
  const [first, second, short] = await recordings.catch((): AudioBuffer[] => [])
  const recording = isFast ? short : turns++ % 2 ? second : first

  if (context.state !== 'running') {
    // A phone pauses the sound while another app is in front.
    await context.resume().catch(() => undefined)
  }

  if (!recording || context.currentTime > wanted + LATEST) {
    return
  }

  const source = context.createBufferSource()
  source.buffer = recording
  // No two pages sound exactly the same.
  source.playbackRate.value = rate * (0.96 + Math.random() * 0.08)

  const volume = context.createGain()
  volume.gain.value = VOLUME
  source.connect(volume).connect(context.destination)
  source.start(Math.max(wanted, context.currentTime))
}
