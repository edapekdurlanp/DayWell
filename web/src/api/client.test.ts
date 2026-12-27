import { afterEach, describe, expect, it, vi } from 'vitest'
import { ApiError, messageOf, send } from './client.ts'

const answer = (status: number, body?: string) =>
  vi.stubGlobal('fetch', vi.fn(() => Promise.resolve(new Response(body, { status }))))

const failure = () => send('PUT', '/settings', {}).then(() => 'worked', messageOf)

afterEach(() => vi.unstubAllGlobals())

describe('requests', () => {
  it('returns the body, or nothing if there is none', async () => {
    answer(200, '{"id":"1"}')
    expect(await send('GET', '/tasks')).toEqual({ id: '1' })

    answer(204)
    expect(await send('DELETE', '/tasks/1')).toBeUndefined()
  })

  it('names the field that was refused', async () => {
    answer(400, '{"code":"invalid_request","errors":{"dayEnd":["The day must end after it starts."]}}')
    expect(await failure()).toBe('Gün bitişi, gün başlangıcından sonra olmalı.')
  })

  it('falls back to what the code says', async () => {
    answer(400, '{"code":"invalid_request","errors":{"somethingNew":["No."]}}')
    expect(await failure()).toBe('Girdiğin bilgilerden biri geçerli değil.')

    answer(409, '{"code":"email_taken"}')
    expect(await failure()).toMatch(/hesap var/)
  })

  it('has something to say about answers that are not from the API', async () => {
    answer(502, '<html>Bad gateway</html>')
    expect(await failure()).toMatch(/^Beklenmeyen bir hata/)

    vi.stubGlobal('fetch', vi.fn(() => Promise.reject(new TypeError('Failed to fetch'))))
    await expect(send('GET', '/tasks')).rejects.toEqual(new ApiError(0, 'offline'))
    expect(await failure()).toMatch(/^Sunucuya ulaşılamıyor/)
  })
})
