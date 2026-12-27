import { ApiError, toError, type Method, type Problem } from '../api/http.ts'
import type { Session, Settings } from '../api/types.ts'
import type { Engine } from './engine.ts'
import type { Storage } from './storage.ts'

export interface Saved {
  /** What the engine wants to have back. */
  calendar: string
  account: Account | null
  sendsEmail: boolean
}

interface Account {
  email: string
  isEmailConfirmed: boolean
  token: string
  /** The server does not know the token any more, for example because the password was changed. */
  isSignedOut: boolean
}

export type News =
  /** The calendar is a different one now, because the server knew more. */
  | { name: 'calendar' }
  | { name: 'session' }
  /** Changes that were made without a connection and are not possible any more. */
  | { name: 'rejected'; count: number }

/** Asks the server, in the name of an account if there is a token. */
export type AskServer = <T = void>(method: Method, path: string, body?: unknown, token?: string) => Promise<T>

interface Parts {
  engine: Engine
  storage: Storage
  askServer: AskServer
  tell(news: News): void
  /** The time zone of the device. */
  timeZone: string
}

interface Credentials {
  email: string
  password: string
}

/** How long to wait after the server could not be reached. */
const RETRY_MS = 60_000

const sameAddress = (one: string, other: string) => one.trim().toLowerCase() === other.trim().toLowerCase()

/**
 * The app behind the screen. It answers what a page asks, keeps the calendar on the device and exchanges it with the
 * server when somebody has signed in and there is a connection.
 */
export class Device {
  readonly #parts: Parts
  #account: Account | null = null
  #sendsEmail = false
  /** Which of the saved calendars the engine has. */
  #revision = 0
  #turn: Promise<unknown> = Promise.resolve()
  #syncing: Promise<void> | null = null
  #retry: ReturnType<typeof setTimeout> | undefined

  constructor(parts: Parts) {
    this.#parts = parts
    parts.engine.create(parts.timeZone)
  }

  async handle(method: Method, path: string, body?: unknown): Promise<unknown> {
    switch (`${method} ${path}`) {
      case 'GET /session':
        return this.#exclusively(() => this.#session())
      case 'POST /account/register':
        await this.#ask(method, path, body)
        return this.#signIn(body as Credentials)
      case 'POST /account/login':
        return this.#signIn(body as Credentials)
      case 'POST /account/logout':
        return this.#signOut(body as { force?: boolean } | undefined)
      case 'DELETE /account':
        await this.#askForAccount(method, path, body)
        return this.#exclusively(() => this.#forget())
    }

    return path.startsWith('/account/') ? this.#askForAccount(method, path, body) : this.#askCalendar(method, path, body)
  }

  /** Somebody looks at the app again, or the connection is back. */
  async wake() {
    await Promise.allSettled([this.#refreshAccount(), this.sync()])
  }

  /** Tells the server what it does not know yet and takes over what it knows better. */
  sync(): Promise<void> {
    this.#syncing ??= this.#exchangeAll().finally(() => {
      this.#syncing = null
    })

    return this.#syncing
  }

  async #askCalendar(method: Method, path: string, body: unknown) {
    const { status, body: answer } = await this.#exclusively(async () => {
      const result = this.#parts.engine.handle(method, path, body)

      if (result.hasChanged) {
        await this.#save()

        if (this.#account) {
          this.#syncSoon()
        }
      }

      return result
    })

    if (status >= 400) {
      throw toError(status, answer as Problem | null)
    }

    return answer ?? undefined
  }

  #session(): Session {
    const { engine } = this.#parts
    const account = this.#account
    const { timeZone } = engine.handle('GET', '/settings').body as Settings

    return {
      user: { email: account?.email ?? null, isGuest: false, isEmailConfirmed: account?.isEmailConfirmed ?? false, timeZone },
      sendsEmail: this.#sendsEmail,
      app: { unsent: engine.pending(), isSignedOut: account?.isSignedOut ?? false },
    }
  }

  async #signIn({ email, password }: Credentials) {
    const { engine, timeZone, tell } = this.#parts
    const { token } = await this.#ask<{ token: string }>('POST', '/devices', { email, password })

    try {
      const { user, sendsEmail } = await this.#ask<Session>('GET', '/session', undefined, token)

      // The one step that waits for the server while nothing else can happen. Either all of it works, or nothing changes.
      await this.#exclusively(async () => {
        const before = engine.save()
        const isSameAccount = this.#account !== null && sameAddress(this.#account.email, email)

        if (this.#account && !isSameAccount && engine.pending() > 0) {
          throw new ApiError(409, 'other_account')
        }

        try {
          // The same account simply goes on after having been signed out. Otherwise, what is in the calendar comes along,
          // unless it belongs to somebody else.
          if (!isSameAccount) {
            if (this.#account) {
              engine.create(timeZone)
            }

            engine.connect()
          }

          const count = engine.merge(await this.#ask('POST', '/sync', engine.nextSync(), token))

          if (count > 0 && !isSameAccount) {
            // The account has no room for what is in this calendar.
            throw new ApiError(409, 'limit_reached')
          }

          if (count > 0) {
            tell({ name: 'rejected', count })
          }
        } catch (error) {
          engine.open(before)
          throw error
        }

        this.#account = { email: user?.email ?? email, isEmailConfirmed: user?.isEmailConfirmed ?? false, token, isSignedOut: false }
        this.#sendsEmail = sendsEmail
        await this.#save()
      })
    } catch (error) {
      this.#leave(token)
      throw error
    }

    this.#syncSoon()
  }

  async #signOut({ force = false }: { force?: boolean } = {}) {
    if (!force) {
      await this.sync().catch(() => undefined)
    }

    const token = await this.#exclusively(async () => {
      if (!force && this.#parts.engine.pending() > 0) {
        throw new ApiError(409, 'unsent_changes')
      }

      const account = this.#account
      await this.#forget()
      return account?.token
    })

    if (token) {
      this.#leave(token)
    }
  }

  /** Whether or not this reaches the server: nobody has the token any more. */
  #leave(token: string) {
    this.#ask('POST', '/account/logout', undefined, token).catch(() => undefined)
  }

  async #forget() {
    this.#parts.engine.create(this.#parts.timeZone)
    this.#account = null
    await this.#save()
  }

  async #refreshAccount() {
    const before = await this.#exclusively(() => this.#account)

    // Without an account there is only one thing to know, and nobody has to ask for it twice.
    if (!before && this.#sendsEmail) {
      return
    }

    const { user, sendsEmail } = await this.#ask<Session>('GET', '/session', undefined, before?.token)

    await this.#change(before?.token, (account) => ({
      account: account && (user ? { ...account, isEmailConfirmed: user.isEmailConfirmed } : { ...account, isSignedOut: true }),
      sendsEmail,
    }))
  }

  /** Remembers something about the account, unless it is a different one by now. */
  #change(token: string | undefined, next: (account: Account | null) => Partial<Pick<Saved, 'account' | 'sendsEmail'>>) {
    return this.#exclusively(async () => {
      if (this.#account?.token !== token) {
        return
      }

      const before = { account: this.#account, sendsEmail: this.#sendsEmail }
      const after = { ...before, ...next(this.#account) }

      if (JSON.stringify(after) !== JSON.stringify(before)) {
        this.#account = after.account
        this.#sendsEmail = after.sendsEmail
        await this.#save()
        this.#parts.tell({ name: 'session' })
      }
    })
  }

  #syncSoon() {
    clearTimeout(this.#retry)
    this.#parts.tell({ name: 'session' })

    this.sync().catch(() => {
      this.#retry = setTimeout(() => this.#syncSoon(), RETRY_MS)
    })
  }

  async #exchangeAll() {
    const { engine, tell } = this.#parts

    do {
      const token = await this.#exclusively(() => (this.#account?.isSignedOut ? undefined : this.#account?.token))

      if (!token) {
        return
      }

      const count = await this.#exchange(token)

      if (count > 0) {
        tell({ name: 'rejected', count })
      }
    } while (engine.pending() > 0)
  }

  /** Returns how many changes were not possible any more. */
  #exchange(token: string) {
    const { engine, tell } = this.#parts

    // If two windows asked at the same time, the server would take one of them for a copy of the app.
    return lock('sync', async () => {
      const request = await this.#exclusively(() => engine.nextSync())
      const answer = await this.#askForAccount<{ calendar: unknown }>('POST', '/sync', request, token)

      return this.#exclusively(async () => {
        // Somebody may have signed out in the meantime.
        if (this.#account?.token !== token) {
          return 0
        }

        const hadPending = engine.pending() > 0
        const count = engine.merge(answer)

        if (hadPending || answer.calendar) {
          await this.#save()
          tell({ name: 'session' })
          tell({ name: 'calendar' })
        }

        return count
      })
    })
  }

  /** Asks with the token of the account and notices when the server does not accept it any more. */
  async #askForAccount<T = void>(method: Method, path: string, body?: unknown, token = this.#account?.token) {
    try {
      return await this.#ask<T>(method, path, body, token)
    } catch (error) {
      if (token && error instanceof ApiError && error.code === 'signed_out') {
        await this.#change(token, (account) => ({ account: account && { ...account, isSignedOut: true } }))
      }

      throw error
    }
  }

  #ask<T = void>(method: Method, path: string, body?: unknown, token?: string) {
    return this.#parts.askServer<T>(method, path, body, token)
  }

  async #save() {
    this.#revision = await this.#parts.storage.write({
      calendar: this.#parts.engine.save(), account: this.#account, sendsEmail: this.#sendsEmail,
    })
  }

  /**
   * One thing after the other, also if the app is open in a second window. Each starts with what the last one has saved.
   * An action must not wait for the server, or nobody could use the calendar meanwhile.
   */
  #exclusively<T>(action: () => T | Promise<T>): Promise<T> {
    const start = async () => {
      const { engine, storage } = this.#parts
      const revision = await storage.revision()

      if (revision !== this.#revision) {
        const saved = await storage.read()

        if (saved) {
          engine.open(saved.calendar)
          this.#account = saved.account
          this.#sendsEmail = saved.sendsEmail
        }

        this.#revision = revision
      }

      return action()
    }

    const turn = this.#turn.then(() => lock('calendar', start))
    this.#turn = turn.catch(() => undefined)

    return turn
  }
}

/** Keeps other windows out. Some places have no locks, but those have no second window either. */
const lock = <T>(name: string, action: () => Promise<T>): Promise<T> =>
  globalThis.navigator?.locks ? (navigator.locks.request(name, action) as Promise<T>) : action()
