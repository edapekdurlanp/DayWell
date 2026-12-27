import { ApiError, request, type Method } from '../api/http.ts'
import { Device, type News } from './device.ts'
import { loadEngine } from './engine.ts'
import { openStorage } from './storage.ts'

/** What the page says to the worker. */
export type ToWorker =
  | { name: 'start'; server: string; timeZone: string }
  | { name: 'ask'; id: number; method: Method; path: string; body?: unknown }
  | { name: 'wake' }

/** What the worker says to the page. */
export type FromWorker =
  | { name: 'answer'; id: number; result: unknown }
  | { name: 'refusal'; id: number; status: number; code: string; fields: string[] }
  | News

/** Long enough for a server that has to wake up first. */
const PATIENCE_MS = 100_000

const tell = (message: FromWorker) => postMessage(message)

// Planning a full calendar can take a moment. In here it does not hold up the page.
let start: (options: { server: string; timeZone: string }) => void
const device = new Promise<{ server: string; timeZone: string }>((resolve) => {
  start = resolve
}).then(async ({ server, timeZone }) => {
  const [engine, storage] = await Promise.all([loadEngine(import.meta.env.ENGINE), openStorage()])

  return new Device({
    engine,
    storage,
    askServer: (method, path, body, token) => request(method, path, {
      server, body, token, credentials: 'omit', signal: AbortSignal.timeout(PATIENCE_MS),
    }),
    tell,
    timeZone,
  })
})

addEventListener('message', async ({ data }: MessageEvent<ToWorker>) => {
  switch (data.name) {
    case 'start':
      return start(data)
    case 'wake':
      return (await device.catch(() => null))?.wake()
    case 'ask':
      try {
        tell({ name: 'answer', id: data.id, result: await (await ready()).handle(data.method, data.path, data.body) })
      } catch (error) {
        const { status, code, fields } = error instanceof ApiError ? error : new ApiError(500, 'unexpected')
        tell({ name: 'refusal', id: data.id, status, code, fields })
      }
  }
})

async function ready() {
  try {
    return await device
  } catch (error) {
    console.error(error)
    throw new ApiError(400, 'engine_failed')
  }
}
