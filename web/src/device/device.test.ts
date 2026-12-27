import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../api/http.ts'
import type { Session } from '../api/types.ts'
import { Device, type AskServer, type News, type Saved } from './device.ts'
import type { Engine } from './engine.ts'
import type { Storage } from './storage.ts'

/** Stands for the calendar in C#, which has tests of its own. This one only knows a list of things. */
function engine(): Engine {
  interface State { items: string[]; hasAccount: boolean; last: number; pending: { number: number; items: string[] }[] }

  const empty: State = { items: [], hasAccount: false, last: 0, pending: [] }
  let state = empty

  return {
    create: () => (state = empty),
    open: (saved) => (state = JSON.parse(saved) as State),
    save: () => JSON.stringify(state),
    pending: () => state.pending.length,
    handle(method, path, body) {
      if (path === '/settings') {
        return { status: 200, body: { timeZone: 'Europe/Istanbul' }, hasChanged: false }
      }

      if (method === 'GET') {
        return { status: 200, body: state.items, hasChanged: false }
      }

      if (!body) {
        return { status: 400, body: { code: 'invalid_request', errors: { title: [''] } }, hasChanged: false }
      }

      const items = [String(body)]
      const last = state.last + 1
      state = { ...state, items: [...state.items, ...items], last, pending: state.hasAccount ? [...state.pending, { number: last, items }] : [] }
      return { status: 204, body: null, hasChanged: true }
    },
    connect() {
      const last = state.last + 1
      state = { ...state, hasAccount: true, last, pending: state.items.length > 0 ? [{ number: last, items: state.items }] : [] }
    },
    nextSync: () => state.pending,
    merge(answer) {
      const { last, items, rejected } = answer as { last: number; items: string[]; rejected: number }
      const pending = state.pending.filter(({ number }) => number > last)
      state = { ...state, pending, items: pending.length > 0 ? state.items : items }
      return rejected
    },
  }
}

const PASSWORD = 'very-secret'
const wait = () => vi.advanceTimersByTimeAsync(0)

class Server {
  /** Which of the requests get through. */
  reaches: (path: string) => boolean = () => true
  sendsEmail = true
  room = 100
  requests: string[] = []
  readonly calendars = new Map<string, string[]>()
  readonly tokens = new Map<string, { email: string; last: number }>()

  readonly ask: AskServer = async (method, path, body, token) => {
    await Promise.resolve()
    this.requests.push(`${method} ${path}`)

    if (!this.reaches(path)) {
      throw new ApiError(0, 'offline')
    }

    return this.#answer(`${method} ${path}`, body, token) as never
  }

  #answer(request: string, body: unknown, token = '') {
    const device = this.tokens.get(token)

    if (request === 'POST /account/register') {
      this.calendars.set((body as { email: string }).email, [])
      return
    }

    if (request === 'POST /devices') {
      const { email, password } = body as { email: string; password: string }

      if (password !== PASSWORD) {
        throw new ApiError(401, 'wrong_credentials')
      }

      const next = `token ${this.requests.length}`
      this.tokens.set(next, { email: email.toLowerCase(), last: 0 })
      return { token: next }
    }

    if (request === 'GET /session') {
      return { user: device ? { email: device.email, isEmailConfirmed: true } : null, sendsEmail: this.sendsEmail }
    }

    if (!device) {
      throw new ApiError(401, 'signed_out')
    }

    if (request === 'POST /account/logout') {
      this.tokens.delete(token)
      return
    }

    const calendar = this.calendars.get(device.email) as string[]
    let rejected = 0

    for (const { number, items } of (body as { number: number; items: string[] }[]).filter((change) => change.number > device.last)) {
      device.last = number

      if (calendar.length + items.length > this.room) {
        rejected++
      } else {
        calendar.push(...items)
      }
    }

    return { calendar: true, items: [...calendar], last: device.last, rejected }
  }
}

function memory(): Storage {
  let saved: Saved | undefined
  let revision = 0

  return {
    revision: () => Promise.resolve(revision),
    read: () => Promise.resolve(saved),
    write(next) {
      saved = structuredClone(next)
      return Promise.resolve(++revision)
    },
  }
}

let server = new Server()

function open(storage = memory()) {
  const news: News[] = []
  const device = new Device({ engine: engine(), storage, askServer: server.ask, tell: (message) => news.push(message), timeZone: 'Europe/Istanbul' })

  return {
    storage,
    news,
    wake: () => device.wake(),
    add: (item: string) => device.handle('POST', '/items', item),
    items: () => device.handle('GET', '/items'),
    session: () => device.handle('GET', '/session') as Promise<Session>,
    signIn: (email = 'ada@example.com', password = PASSWORD) => device.handle('POST', '/account/login', { email, password }),
    signOut: (force = false) => device.handle('POST', '/account/logout', { force }),
    device,
  }
}

const refusal = (promise: Promise<unknown>) => promise.then(() => 'worked', (error: ApiError) => error.code)

beforeEach(() => {
  vi.useFakeTimers()
  server = new Server()
  server.calendars.set('ada@example.com', ['from ada'])
  server.calendars.set('bob@example.com', ['from bob'])
})

afterEach(() => vi.useRealTimers())

describe('an app without an account', () => {
  it('keeps the calendar on the device', async () => {
    const app = open()
    await app.add('one')
    await app.wake()

    expect(await open(app.storage).items()).toEqual(['one'])
    expect((await app.session()).user).toMatchObject({ email: null, timeZone: 'Europe/Istanbul' })
  })

  it('asks the server only whether it sends mails, and that only once', async () => {
    const app = open()
    await app.wake()
    await app.add('one')
    await app.wake()

    expect(server.requests).toEqual(['GET /session'])
    expect((await app.session()).sendsEmail).toBe(true)
  })

  it('says what is wrong with a request like the server does', async () => {
    const error = await open().device.handle('POST', '/items').catch((e: unknown) => e)
    expect(error).toEqual(new ApiError(400, 'invalid_request', ['title']))
  })
})

describe('signing in', () => {
  it('brings along what is in the calendar', async () => {
    const app = open()
    await app.add('one')
    await app.signIn()

    expect(await app.items()).toEqual(['from ada', 'one'])
    expect(server.calendars.get('ada@example.com')).toEqual(['from ada', 'one'])
    expect((await app.session()).user?.email).toBe('ada@example.com')
  })

  it('creates an account first if somebody is new', async () => {
    const app = open()
    await app.add('one')
    await app.device.handle('POST', '/account/register', { email: 'eva@example.com', password: PASSWORD })

    expect(server.calendars.get('eva@example.com')).toEqual(['one'])
  })

  it.each(['/devices', '/session', '/sync'])('changes nothing if the connection breaks at %s', async (path) => {
    const app = open()
    await app.add('one')
    server.reaches = (other) => other !== path

    expect(await refusal(app.signIn())).toBe('offline')
    expect(await app.items()).toEqual(['one'])
    expect((await app.session()).user?.email).toBeNull()
    expect(server.tokens.size, 'tokens that nobody uses').toBe(0)

    server.reaches = () => true
    await app.signIn()
    expect(await app.items()).toEqual(['from ada', 'one'])
  })

  it('changes nothing if the password is wrong', async () => {
    const app = open()
    await app.add('one')

    expect(await refusal(app.signIn('ada@example.com', 'wrong'))).toBe('wrong_credentials')
    expect(await app.items()).toEqual(['one'])
  })

  it('changes nothing if the account has no room', async () => {
    server.room = 1
    const app = open()
    await app.add('one')

    expect(await refusal(app.signIn())).toBe('limit_reached')
    expect(await app.items()).toEqual(['one'])
    expect((await app.session()).user?.email).toBeNull()
    expect(server.calendars.get('ada@example.com')).toEqual(['from ada'])
  })
})

describe('an app with an account', () => {
  it('sends every change right away', async () => {
    const app = open()
    await app.signIn()
    await app.add('one')
    await wait()

    expect(server.calendars.get('ada@example.com')).toEqual(['from ada', 'one'])
    expect((await app.session()).app).toEqual({ unsent: 0, isSignedOut: false })
  })

  it('goes on without a connection and tries again by itself', async () => {
    const app = open()
    await app.signIn()
    server.reaches = () => false
    await app.add('one')
    await app.add('two')
    await wait()
    expect((await app.session()).app?.unsent).toBe(2)

    server.reaches = () => true
    await vi.advanceTimersByTimeAsync(60_000)
    expect(server.calendars.get('ada@example.com')).toEqual(['from ada', 'one', 'two'])
    expect((await app.session()).app?.unsent).toBe(0)
  })

  it('remembers unsent changes when it is closed', async () => {
    const app = open()
    await app.signIn()
    server.reaches = () => false
    await app.add('one')
    server.reaches = () => true

    await open(app.storage).wake()
    expect(server.calendars.get('ada@example.com')).toEqual(['from ada', 'one'])
  })

  it('takes over what was done elsewhere and says so', async () => {
    const app = open()
    await app.signIn()
    server.calendars.get('ada@example.com')?.push('from the website')
    app.news.length = 0
    await app.wake()

    expect(await app.items()).toEqual(['from ada', 'from the website'])
    expect(app.news).toContainEqual({ name: 'calendar' })
  })

  it('says how many changes were not possible any more', async () => {
    const app = open()
    await app.signIn()
    server.reaches = () => false
    await app.add('one')
    await app.add('two')
    server.reaches = () => true
    server.room = 2
    await app.wake()

    expect(app.news).toContainEqual({ name: 'rejected', count: 1 })
    expect(await app.items()).toEqual(['from ada', 'one'])
  })

  it('keeps its calendar when the server does not know it any more', async () => {
    const app = open()
    await app.signIn()
    server.tokens.clear()
    await app.add('one')
    await wait()
    expect((await app.session()).app).toEqual({ unsent: 1, isSignedOut: true })
    expect(await app.items()).toEqual(['from ada', 'one'])

    await app.signIn('Ada@example.com')
    await wait()
    expect((await app.session()).app).toEqual({ unsent: 0, isSignedOut: false })
  })
})

describe('leaving an account', () => {
  it('empties the calendar', async () => {
    const app = open()
    await app.signIn()
    await app.signOut()
    await wait()

    expect(await app.items()).toEqual([])
    expect((await app.session()).user?.email).toBeNull()
    expect(server.tokens.size).toBe(0)
  })

  it('does not lose changes unless somebody insists', async () => {
    const app = open()
    await app.signIn()
    server.reaches = () => false
    await app.add('one')

    expect(await refusal(app.signOut())).toBe('unsent_changes')
    expect(await app.items()).toEqual(['from ada', 'one'])

    await app.signOut(true)
    expect(await app.items()).toEqual([])
  })

  it('never mixes the calendars of two people', async () => {
    const app = open()
    await app.signIn()
    server.tokens.clear()
    await app.add('unsent')
    await wait()
    expect(await refusal(app.signIn('bob@example.com'))).toBe('other_account')

    await app.signIn('ada@example.com')
    await wait()
    server.tokens.clear()
    await app.signIn('bob@example.com')
    expect(await app.items()).toEqual(['from bob'])
    expect(server.calendars.get('bob@example.com')).toEqual(['from bob'])
  })
})

describe('two windows', () => {
  it('work on the same calendar', async () => {
    const one = open()
    const other = open(one.storage)
    await one.signIn()
    await other.add('from the other')
    await one.add('from the one')
    await wait()

    expect(await one.items()).toEqual(['from ada', 'from the other', 'from the one'])
    expect(await other.items()).toEqual(await one.items())
    expect(server.calendars.get('ada@example.com')).toEqual(await one.items())
  })
})
