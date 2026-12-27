import { ApiError, type Method } from '../api/http.ts'
import { queryClient } from '../api/queryClient.ts'
import { browserTimeZone } from '../calendar/dates.ts'
import { notify } from '../ui/notices.ts'
import { SERVER } from './place.ts'
import type { FromWorker, ToWorker } from './worker.ts'

const SYNC_EVERY_MS = 5 * 60_000

interface Question {
  resolve(result: unknown): void
  reject(error: ApiError): void
}

const questions = new Map<number, Question>()
let lastId = 0

const worker = new Worker(new URL('./worker.ts', import.meta.url), { type: 'module' })
const say = (message: ToWorker) => worker.postMessage(message)

/** Asks the calendar on this device. It understands the same requests as the server. */
export function askDevice<T>(method: Method, path: string, body?: unknown): Promise<T> {
  const id = ++lastId
  say({ name: 'ask', id, method, path, body })

  return new Promise<unknown>((resolve, reject) => questions.set(id, { resolve, reject })) as Promise<T>
}

worker.addEventListener('message', ({ data }: MessageEvent<FromWorker>) => {
  switch (data.name) {
    case 'answer':
      questions.get(data.id)?.resolve(data.result)
      questions.delete(data.id)
      break
    case 'refusal':
      questions.get(data.id)?.reject(new ApiError(data.status, data.code, data.fields))
      questions.delete(data.id)
      break
    case 'calendar':
      void queryClient.invalidateQueries({ queryKey: ['mine'] })
      break
    case 'session':
      void queryClient.invalidateQueries({ queryKey: ['session'] })
      break
    case 'rejected':
      notify(`Takvimin başka bir cihazda değiştiği için buradaki ${data.count} değişiklik uygulanamadı.`)
  }
})

// The script of the worker itself could not be loaded or started.
worker.addEventListener('error', () => {
  questions.forEach(({ reject }) => reject(new ApiError(400, 'engine_failed')))
  questions.clear()
})

say({ name: 'start', server: SERVER, timeZone: browserTimeZone() })

/** There may be news from other devices, and another window may have changed the calendar as well. */
function wake() {
  if (document.visibilityState === 'visible') {
    say({ name: 'wake' })
    void queryClient.invalidateQueries({ queryKey: ['mine'] })
  }
}

say({ name: 'wake' })
setInterval(wake, SYNC_EVERY_MS)
window.addEventListener('online', wake)
document.addEventListener('visibilitychange', wake)

// Asks the browser not to throw the calendar away when it runs out of space.
void navigator.storage?.persist?.()
