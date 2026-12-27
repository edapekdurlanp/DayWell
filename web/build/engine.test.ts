import { existsSync } from 'node:fs'
import { resolve } from 'node:path'
import { pathToFileURL } from 'node:url'
import { beforeAll, describe, expect, it } from 'vitest'
import { loadEngine, type Engine } from '../src/device/engine.ts'

interface Request {
  version: number | null
  lastOperation: number
  operations: { number: number; path: string; body: object }[]
}

const file = resolve('engine/wwwroot/_framework/dotnet.js')

/**
 * The calendar itself is tested in C#. This is about what can get lost on the way to WebAssembly, because the build
 * leaves out everything that looks unused. Without the .NET SDK there is no engine to test, but CI always has one.
 */
describe.skipIf(!existsSync(file) && !process.env.CI)('the engine', () => {
  let engine: Engine

  const day = (days: number) => new Date(Date.now() + days * 86_400_000).toISOString().slice(0, 10)
  const get = <T>(path: string) => engine.handle('GET', path).body as T
  const calendar = () => get<{ events: object[]; blocks: object[] }>(`/calendar?from=${day(-1)}&to=${day(40)}`)

  beforeAll(async () => {
    engine = await loadEngine(pathToFileURL(file).href)
  })

  it('knows the time zones of the world', () => {
    engine.create('Europe/Istanbul')
    expect(get('/settings')).toMatchObject({ timeZone: 'Europe/Istanbul', dayStart: '09:00' })

    engine.create('Nowhere/Land')
    expect(get<{ timeZone: string }>('/settings').timeZone).toMatch(/^[A-Z]/)
  })

  it('plans tasks around events', () => {
    engine.create('Europe/Berlin')
    const event = { title: 'Ders', start: `${day(2)}T10:00`, end: `${day(2)}T11:00`, repeat: { frequency: 'weekly', interval: 1 } }
    const task = { title: 'Rapor', minutes: 90, deadline: day(5), priority: 'high' }

    expect(engine.handle('POST', '/events', event)).toMatchObject({ status: 201, hasChanged: true })
    expect(engine.handle('POST', '/tasks', task)).toMatchObject({ status: 201, body: { title: 'Rapor', unplacedMinutes: 0 } })
    expect(calendar().events.length).toBeGreaterThan(4)
    expect(calendar().blocks.length).toBeGreaterThan(0)
  })

  it('checks what it is asked', () => {
    expect(engine.handle('POST', '/events', { title: '', start: `${day(1)}T10:00`, end: `${day(1)}T11:00` }))
      .toMatchObject({ status: 400, hasChanged: false, body: { code: 'invalid_request', errors: { title: [expect.any(String)] } } })
    expect(engine.handle('GET', '/events/01a2b861-9f49-7b02-9107-bdba9659f501')).toMatchObject({ status: 404 })
    expect(engine.handle('POST', '/tasks', { title: 5 })).toMatchObject({ status: 400 })
  })

  it('can be closed and opened again', () => {
    const before = calendar()
    const saved = engine.save()
    engine.create('Europe/Berlin')
    expect(calendar()).toEqual({ events: [], blocks: [] })

    engine.open(saved)
    expect(calendar()).toEqual(before)
  })

  it('exchanges its calendar with a server', () => {
    const before = calendar()
    engine.connect()
    expect(engine.pending()).toBe(1)

    const { version, lastOperation, operations: [handover] } = engine.nextSync() as Request
    expect([version, lastOperation]).toEqual([null, 0])
    expect(handover?.path).toBe('/import')

    expect(engine.merge({ version: 7, lastOperation: handover?.number, calendar: handover?.body, rejected: [] })).toBe(0)
    expect(engine.pending()).toBe(0)
    expect(engine.nextSync()).toEqual({ version: 7, lastOperation: handover?.number, operations: [] })
    expect(calendar()).toEqual(before)
  })
})
