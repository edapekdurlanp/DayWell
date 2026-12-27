export type Method = 'GET' | 'POST' | 'PUT' | 'DELETE'

export class ApiError extends Error {
  readonly status: number
  readonly code: string
  /** The parts of the request that were not accepted. */
  readonly fields: string[]

  constructor(status: number, code: string, fields: string[] = []) {
    super(code)
    this.status = status
    this.code = code
    this.fields = fields
  }
}

export interface Problem {
  code?: string
  errors?: object
}

export const toError = (status: number, problem: Problem | null) =>
  new ApiError(status, problem?.code ?? 'unexpected', Object.keys(problem?.errors ?? {}))

interface Options {
  /** The address of the server if the page comes from somewhere else. */
  server?: string
  body?: unknown
  /** Says which app is asking. The website has a cookie instead. */
  token?: string
  /** Neither sends nor keeps cookies. */
  credentials?: 'omit'
  signal?: AbortSignal
}

/** Asks the server. */
export async function request<T = void>(
  method: Method, path: string, { server = '', body, token, credentials, signal }: Options = {},
): Promise<T> {
  const headers = new Headers()

  if (body !== undefined) {
    headers.set('Content-Type', 'application/json')
  }

  if (token) {
    headers.set('Authorization', `Bearer ${token}`)
  }

  let response: Response

  try {
    response = await fetch(`${server}/api${path}`, {
      method, headers, credentials, signal, body: body === undefined ? undefined : JSON.stringify(body),
    })
  } catch {
    throw new ApiError(0, 'offline')
  }

  if (!response.ok) {
    throw toError(response.status, (await response.json().catch(() => null)) as Problem | null)
  }

  return (response.status === 204 ? undefined : await response.json()) as T
}
