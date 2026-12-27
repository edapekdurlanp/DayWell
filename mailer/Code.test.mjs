import assert from 'node:assert/strict'
import { createHash } from 'node:crypto'
import { readFileSync } from 'node:fs'
import { beforeEach, test } from 'node:test'
import vm from 'node:vm'

const NOW = Date.UTC(2027, 0, 4, 5)
const MINUTE = 60 * 1000
const DAY = 24 * 60 * MINUTE

const mail = { to: 'ada@example.com', subject: 'Hatırlatma: Ders, 09:00', text: 'Ders', html: '<p>Ders</p>', from: 'DayWell' }

/** What the script does in a Google account, without a Google account. */
class Google {
  now = NOW
  properties = { secret: 'gizli' }
  cache = new Map()
  mails = []
  quota = 100
  timers = []
  calls = []
  log = []

  /** What the server answers, call after call. */
  answers = ['ok']

  constructor() {
    const google = this
    const text = (content) => ({ content, setMimeType(type) { this.type = type; return this } })
    const say = (line) => google.log.push(String(line))

    this.script = vm.createContext({
      console: { log: say, warn: say, error: say },
      Date: class extends Date { static now = () => google.now },
      PropertiesService: {
        getScriptProperties: () => ({
          getProperty: (name) => google.properties[name] ?? null,
          getProperties: () => ({ ...google.properties }),
          setProperty: (name, value) => { google.properties[name] = String(value) },
          setProperties: (values) => Object.assign(google.properties, values),
        }),
      },
      CacheService: { getScriptCache: () => ({ get: (key) => google.cache.get(key) ?? null, put: (key, value) => google.cache.set(key, value) }) },
      ContentService: { MimeType: { JSON: 'application/json' }, createTextOutput: text },
      MailApp: {
        getRemainingDailyQuota: () => google.quota,
        sendEmail(message) {
          if (!message.to.includes('.')) {
            throw new Error(`Invalid email: ${message.to}`)
          }
          google.mails.push({ ...message })
        },
      },
      ScriptApp: {
        getProjectTriggers: () => [...google.timers],
        deleteTrigger: (timer) => { google.timers = google.timers.filter((other) => other !== timer) },
        newTrigger: (name) => ({ timeBased: () => ({ after: (wait) => ({ create: () => google.timers.push({ name, at: google.now + wait }) }) }) }),
      },
      UrlFetchApp: {
        fetch(url) {
          google.calls.push(url)
          const next = google.answers.shift() ?? 'ok'
          if (next instanceof Error) {
            throw next
          }
          return { getContentText: () => next }
        },
      },
      Utilities: {
        Charset: { UTF_8: 'utf8' },
        DigestAlgorithm: { SHA_256: 'sha256' },
        computeDigest: (algorithm, value, charset) => createHash(algorithm).update(value, charset).digest(),
        base64Encode: (bytes) => bytes.toString('base64'),
        getUuid: () => 'c0ffee00-0000-4000-8000-000000000000',
        sleep: (wait) => { google.now += wait },
      },
    })
    vm.runInContext(readFileSync(new URL('Code.js', import.meta.url), 'utf8'), this.script)
  }

  post(request) {
    const { content, type } = this.script.doPost({ postData: { contents: typeof request === 'string' ? request : JSON.stringify(request) } })
    assert.equal(type, 'application/json')
    return JSON.parse(content)
  }

  /** Lets the time pass until no timer is left, at most this long. */
  pass(time) {
    const end = this.now + time

    for (let timer; (timer = this.timers.find(({ at }) => at <= end)); ) {
      this.now = Math.max(this.now, timer.at)
      this.script[timer.name]()
    }

    this.now = end
  }
}

let google

beforeEach(() => {
  google = new Google()
})

test('sends a mail in the name of DayWell', () => {
  assert.deepEqual(google.post({ secret: 'gizli', mail }), { ok: true, error: null })
  assert.deepEqual(google.mails, [
    { to: 'ada@example.com', subject: 'Hatırlatma: Ders, 09:00', body: 'Ders', htmlBody: '<p>Ders</p>', name: 'DayWell' },
  ])
})

test('sends the same mail only once', () => {
  google.post({ secret: 'gizli', mail })
  assert.equal(google.post({ secret: 'gizli', mail }).ok, true)
  assert.equal(google.post({ secret: 'gizli', mail: { ...mail, text: 'Ders, bir gün sonra' } }).ok, true)
  assert.equal(google.mails.length, 2)
})

test('does nothing without the right secret', () => {
  for (const secret of [undefined, '', 'yanlış', null]) {
    assert.deepEqual(google.post({ secret, mail }), { ok: false, error: 'wrong secret' })
    assert.equal(google.post({ secret, wakeUp: { at: new Date(NOW + DAY), url: 'https://daywell.test/health' } }).ok, false)
  }

  // Not even before the set-up, when there is no secret yet.
  google.properties = {}
  assert.equal(google.post({ secret: null, mail }).ok, false)
  assert.equal(google.post({ mail }).ok, false)
  assert.deepEqual([google.mails, google.timers], [[], []])
})

test('says that the limit for the day is reached', () => {
  google.quota = 0
  assert.deepEqual(google.post({ secret: 'gizli', mail }), { ok: false, error: 'daily limit reached' })

  // The mail has not gone out, so it is not skipped the next day.
  google.quota = 100
  assert.equal(google.post({ secret: 'gizli', mail }).ok, true)
  assert.equal(google.mails.length, 1)
})

test('sends to one address and not to a list', () => {
  for (const to of ['ada@example.com,kerem@example.com', 'ada@example.com;x', 'Ada <ada@example.com>', 'ada@example.com\n', 'ada', '', null]) {
    assert.deepEqual(google.post({ secret: 'gizli', mail: { ...mail, to } }), { ok: false, error: 'not one address' })
  }

  assert.deepEqual(google.mails, [])
})

test('keeps addresses out of its answers', () => {
  assert.deepEqual(google.post({ secret: 'gizli', mail: { ...mail, to: 'ada@yok' } }), { ok: false, error: 'failed' })
  assert.match(google.log.join(), /Invalid email: ada@yok/)
  assert.deepEqual(google.post('{'), { ok: false, error: 'failed' })
})

test('wakes the server up at the wanted time', () => {
  const at = NOW + 3 * 60 * MINUTE
  assert.equal(google.post({ secret: 'gizli', wakeUp: { at: new Date(at), url: 'https://daywell.test/health' } }).ok, true)

  google.pass(3 * 60 * MINUTE - 1)
  assert.deepEqual(google.calls, [])
  google.pass(1)
  assert.deepEqual(google.calls, ['https://daywell.test/health'])
  assert.deepEqual(google.timers, [])
})

test('has only one alarm', () => {
  const wakeUp = (hours) => google.post({ secret: 'gizli', wakeUp: { at: new Date(NOW + hours * 60 * MINUTE), url: 'https://daywell.test/health' } })
  wakeUp(5)
  wakeUp(2)
  wakeUp(4)
  google.pass(4 * 60 * MINUTE - 1)
  assert.deepEqual(google.calls, [])
  google.pass(DAY)
  assert.equal(google.calls.length, 1)
})

test('reaches an alarm that is a year away', () => {
  google.post({ secret: 'gizli', wakeUp: { at: new Date(NOW + 365 * DAY), url: 'https://daywell.test/health' } })
  google.pass(365 * DAY - 1)
  assert.deepEqual(google.calls, [])
  google.pass(MINUTE)
  assert.equal(google.calls.length, 1)
})

test('calls at once when the time has already come', () => {
  google.post({ secret: 'gizli', wakeUp: { at: new Date(NOW - 5 * MINUTE), url: 'https://daywell.test/health' } })
  google.pass(MINUTE)
  assert.equal(google.calls.length, 1)
})

test('calls again until the server is up, and gives up some time', () => {
  google.answers = [new Error('Timeout'), '<html>Waking up</html>', 'ok']
  google.post({ secret: 'gizli', wakeUp: { at: new Date(NOW), url: 'https://daywell.test/health' } })
  google.pass(MINUTE)
  assert.equal(google.calls.length, 3)

  google.answers = Array(9).fill('<html>Bad gateway</html>')
  google.post({ secret: 'gizli', wakeUp: { at: new Date(google.now), url: 'https://daywell.test/health' } })
  google.pass(MINUTE)
  assert.equal(google.calls.length, 3 + 4)
})

test('the set-up shows the secret and keeps it when it runs again', () => {
  google.properties = {}
  google.script.setUp()
  assert.match(google.log.join(), /Email__GoogleScriptSecret = c0ffee00-0000-4000-8000-000000000000/)
  assert.equal(google.properties.secret, 'c0ffee00-0000-4000-8000-000000000000')

  google.properties.secret = 'gizli'
  google.script.setUp()
  assert.equal(google.properties.secret, 'gizli')
})
