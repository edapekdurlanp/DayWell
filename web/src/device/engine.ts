import type { Method } from '../api/http.ts'

/** The calendar from src/DayWell.Device, compiled from C# to WebAssembly. */
export interface Engine {
  /** Starts with an empty calendar. */
  create(timeZone: string): void
  /** Goes on with a calendar that was saved. */
  open(saved: string): void
  save(): string
  handle(method: Method, path: string, body?: unknown): Answer
  /** From now on the calendar belongs to an account. */
  connect(): void
  /** How many changes the server does not know yet. */
  pending(): number
  nextSync(): unknown
  /** Takes over the answer of the server and returns how many changes were not possible any more. */
  merge(answer: unknown): number
}

export interface Answer {
  status: number
  body: unknown
  /** There is something new to save. */
  hasChanged: boolean
}

interface Exports {
  Create(timeZone: string): void
  Open(saved: string): void
  Save(): string
  Handle(method: string, path: string, body: string | null): string
  Connect(): void
  Pending(): number
  NextSync(): string
  Merge(answer: string): number
}

interface Runtime {
  getConfig(): { mainAssemblyName: string }
  getAssemblyExports(assembly: string): Promise<{ DayWell: { Device: { Device: Exports } } }>
}

export async function loadEngine(address: string): Promise<Engine> {
  const { dotnet } = (await import(/* @vite-ignore */ address)) as { dotnet: { create(): Promise<Runtime> } }
  const { getAssemblyExports, getConfig } = await dotnet.create()
  const device = (await getAssemblyExports(getConfig().mainAssemblyName)).DayWell.Device.Device

  return {
    create: (timeZone) => device.Create(timeZone),
    open: (saved) => device.Open(saved),
    save: () => device.Save(),
    handle: (method, path, body) =>
      JSON.parse(device.Handle(method, path, body === undefined ? null : JSON.stringify(body))) as Answer,
    connect: () => device.Connect(),
    pending: () => device.Pending(),
    nextSync: () => JSON.parse(device.NextSync()) as unknown,
    merge: (answer) => device.Merge(JSON.stringify(answer)),
  }
}
