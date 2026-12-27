/**
 * Uses a finished app the way a person would who has no connection: plans a task, starts the app again and looks
 * whether the task is still there.
 *
 *   node try.mjs windows <program>
 *   node try.mjs linux <program>
 *   node try.mjs android <apk>
 */
import { execFileSync, spawn } from 'node:child_process'
import { once } from 'node:events'
import { writeFileSync } from 'node:fs'
import { setTimeout as sleep } from 'node:timers/promises'

const [platform, file] = process.argv.slice(2)
const APP = 'io.github.edapekdurlanp.daywell'
const PORT = 9222
const PATIENCE = 90_000

/** Asks again and again until there is an answer. */
async function until(what, ask) {
  const end = Date.now() + PATIENCE
  let problem

  while (Date.now() < end) {
    try {
      const answer = await ask()
      if (answer) {
        return answer
      }
    } catch (error) {
      problem = error
    }
    await sleep(500)
  }

  throw new Error(`Waited too long for ${what}`, { cause: problem })
}

/** The web views of Windows and Android speak the protocol of the Chrome developer tools. */
async function connectToDevTools() {
  const page = await until('the page', async () => {
    const targets = await (await fetch(`http://127.0.0.1:${PORT}/json/list`)).json()
    return targets.find((target) => target.type === 'page' && target.url.startsWith('http'))
  })

  const socket = new WebSocket(page.webSocketDebuggerUrl)
  await once(socket, 'open')
  const waiting = new Map()

  socket.addEventListener('message', ({ data }) => {
    const { id, error, result } = JSON.parse(data)
    const problem = error ?? result?.exceptionDetails
    const { resolve, reject } = waiting.get(id) ?? {}
    waiting.delete(id)

    if (problem) {
      reject?.(new Error(JSON.stringify(problem)))
    } else {
      resolve?.(result)
    }
  })

  // An app that crashes does not answer any more.
  socket.addEventListener('close', () => {
    for (const { reject } of waiting.values()) {
      reject(new Error('The app has closed the connection'))
    }
  })

  let last = 0

  function send(method, params) {
    const id = ++last
    const answer = Promise.withResolvers()
    waiting.set(id, answer)
    socket.send(JSON.stringify({ id, method, params }))
    return answer.promise
  }

  async function run(action, ...values) {
    const expression = `(${action})(...${JSON.stringify(values)})`
    return (await send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true })).result.value
  }

  // On a slow computer it is still loading.
  await until('the page to load', () => run(() => document.querySelector('.bar') !== null))

  return {
    run,
    picture: async () => Buffer.from((await send('Page.captureScreenshot', { format: 'png' })).data, 'base64'),
    disconnect: () => socket.close(),
  }
}

/** The web view of Linux speaks WebDriver. */
async function connectToWebDriver(capabilities) {
  async function send(method, path, body) {
    const answer = await fetch(`http://127.0.0.1:${PORT}${path}`, { method, body: body && JSON.stringify(body) })
    const { value } = await answer.json()
    if (!answer.ok) {
      throw new Error(JSON.stringify(value))
    }
    return value
  }

  await until('the driver', async () => (await send('GET', '/status')).ready)
  const { sessionId } = await send('POST', '/session', { capabilities: { alwaysMatch: capabilities } })
  const session = `/session/${sessionId}`
  await send('POST', `${session}/timeouts`, { script: PATIENCE })

  return {
    run: async (action, ...values) => {
      const script = `const done = arguments[1]; (${action})(...arguments[0]).then((value) => done({ value }), (error) => done({ error: String(error) }))`
      const { value, error } = await send('POST', `${session}/execute/async`, { script, args: [values] })
      if (error) {
        throw new Error(error)
      }
      return value
    },
    picture: async () => Buffer.from(await send('GET', `${session}/screenshot`), 'base64'),
    disconnect: () => send('DELETE', session),
  }
}

const adb = (...command) => execFileSync('adb', command, { encoding: 'utf8' }).trim()
const screen = () => execFileSync('adb', ['exec-out', 'screencap', '-p'], { maxBuffer: 50_000_000 })

const platforms = {
  windows: {
    async open() {
      const env = { ...process.env, WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS: `--remote-debugging-port=${PORT}` }
      const program = spawn(file, { env, stdio: 'inherit' })
      const page = await connectToDevTools()

      async function close() {
        page.disconnect()
        program.kill()
        await once(program, 'exit')
      }

      return { ...page, close }
    },
  },

  linux: {
    prepare() {
      const driver = spawn('WebKitWebDriver', [`--port=${PORT}`], { env: { ...process.env, TAURI_WEBVIEW_AUTOMATION: 'true' }, stdio: 'inherit' })
      driver.unref()
      return () => driver.kill()
    },
    async open() {
      const page = await connectToWebDriver({ 'webkitgtk:browserOptions': { binary: file, args: [] } })
      return { ...page, close: page.disconnect }
    },
  },

  android: {
    prepare() {
      adb('install', '-r', file)
      adb('shell', 'cmd', 'connectivity', 'airplane-mode', 'enable')
      return () => console.log(adb('logcat', '-d', '-b', 'crash'))
    },
    async open() {
      adb('shell', 'am', 'start', '-n', `${APP}/.MainActivity`)
      const process = await until('the app', () => adb('shell', 'pidof', APP))
      adb('forward', `tcp:${PORT}`, `localabstract:webview_devtools_remote_${process}`)
      const page = await connectToDevTools()

      function close() {
        page.disconnect()
        adb('shell', 'am', 'force-stop', APP)
      }

      return { ...page, picture: screen, close }
    },
  },
}

// The next two run in the page.

async function addTask(title) {
  async function find(selector, text = '') {
    for (let wait = 0; wait < 60_000; wait += 200) {
      const found = [...document.querySelectorAll(selector)].find((element) => element.textContent.includes(text))
      if (found) {
        return found
      }
      await new Promise((resolve) => setTimeout(resolve, 200))
    }
    throw new Error(`${selector} with "${text}" is missing. The page says: ${document.body.innerText}`)
  }

  const add = await find('.bar button', 'İş ekle')
  add.click()

  // React only listens to changes that come from the user, and this is how they look.
  const input = await find('.panel.is-open input')
  Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set.call(input, title)
  input.dispatchEvent(new Event('input', { bubbles: true }))

  const save = await find('.panel.is-open button', 'Ekle ve yerleştir')
  save.click()
  await find('.panel.is-open .timeline', title)
}

async function listTasks() {
  const pause = (milliseconds) => new Promise((resolve) => setTimeout(resolve, milliseconds))
  const button = () => [...document.querySelectorAll('.bar button')].find((element) => element.textContent === 'İşler')

  for (let wait = 0; wait < 60_000 && !button(); wait += 200) {
    await pause(200)
  }

  button().click()
  await pause(1500)
  return [...document.querySelectorAll('.panel.is-open .task b')].map((element) => element.textContent)
}

const { prepare, open } = platforms[platform]
const cleanUp = await prepare?.()
const title = `Rapor yaz ${new Date().toLocaleTimeString('tr')}`
let app

try {
  app = await open()
  await app.run(addTask, title)
  writeFileSync(`${platform}-1.png`, await app.picture())
  await app.close()

  app = await open()
  const tasks = await app.run(listTasks)
  writeFileSync(`${platform}-2.png`, await app.picture())

  if (!tasks.includes(title)) {
    throw new Error(`"${title}" is gone after a restart. The tasks are: ${tasks.join(', ') || 'none'}`)
  }

  console.log('The app plans without a connection and remembers it.')
} finally {
  await app?.close()
  await cleanUp?.()
}
