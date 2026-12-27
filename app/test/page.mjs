/** Uses the app from inside its page, through the protocols that browsers offer to tests. */
import { once } from 'node:events'
import { until } from './tools.mjs'

export const PORT = 9222

/** The web views of Windows and Android speak the protocol of the Chrome developer tools. */
export async function connectToDevTools() {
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

  async function runInPage(action, ...values) {
    const expression = `(${action})(...${JSON.stringify(values)})`
    return (await send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true })).result.value
  }

  // On a slow computer it is still loading.
  await until('the page to load', () => runInPage(() => document.querySelector('.bar') !== null))

  return {
    addTask: (title) => runInPage(addTask, title),
    findTask: (title) => runInPage(findTask, title),
    picture: async () => Buffer.from((await send('Page.captureScreenshot', { format: 'png' })).data, 'base64'),
    disconnect: () => socket.close(),
  }
}

/** The web view of Linux speaks WebDriver. */
export async function connectToWebDriver(capabilities) {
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
  await send('POST', `${session}/timeouts`, { script: 90_000 })

  async function runInPage(action, ...values) {
    const script = `const done = arguments[1]; (${action})(...arguments[0]).then(() => done(), (error) => done(String(error)))`
    const problem = await send('POST', `${session}/execute/async`, { script, args: [values] })
    if (problem) {
      throw new Error(problem)
    }
  }

  return {
    addTask: (title) => runInPage(addTask, title),
    findTask: (title) => runInPage(findTask, title),
    picture: async () => Buffer.from(await send('GET', `${session}/screenshot`), 'base64'),
    disconnect: () => send('DELETE', session),
  }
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

async function findTask(title) {
  for (let wait = 0; wait < 60_000; wait += 200) {
    if (document.querySelector('.panel.is-open')) {
      if ([...document.querySelectorAll('.panel.is-open .task b')].some((element) => element.textContent === title)) {
        return
      }
    } else {
      [...document.querySelectorAll('.bar button')].find((element) => element.textContent === 'İşler')?.click()
    }
    await new Promise((resolve) => setTimeout(resolve, 200))
  }
  throw new Error(`"${title}" is missing. The page says: ${document.body.innerText}`)
}
