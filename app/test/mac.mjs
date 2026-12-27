/** Uses the app on a Mac through what the system tells a screen reader. */
import { readFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import { run, until } from './tools.mjs'

const script = (action, ...values) => run('osascript', '-l', 'JavaScript', '-e', `(${action})(...${JSON.stringify(values)})`)

// The next three run in the script.

function press(app, name) {
  const window = Application('System Events').processes.byName(app).windows[0]
  const button = window.entireContents().find((element) => element.role() === 'AXButton' && element.name() === name)
  button.actions.byName('AXPress').perform()
  return true
}

function type(app, text) {
  const system = Application('System Events')
  const window = system.processes.byName(app).windows[0]

  if (window.entireContents().some((element) => element.role() === 'AXTextField' && element.focused())) {
    system.keystroke(text)
    system.keyCode(36)
    return true
  }
}

function listNames(app) {
  const window = Application('System Events').processes.byName(app).windows[0]
  return window.entireContents().map((element) => element.name()).join('\n')
}

export function withScreenReader(app) {
  const choose = (name) => until(`"${name}"`, () => script(press, app, name))
  const see = (name) => until(`"${name}"`, () => script(listNames, app).split('\n').some((line) => line.startsWith(name)))

  return {
    async addTask(title) {
      await choose('İş ekle')
      await until('the form', () => script(type, app, title))
      await see(`${title}, `)
    },

    async findTask(title) {
      await choose('İşler')
      await see(title)
    },
  }
}

export function takePictureOfMac() {
  const file = join(tmpdir(), 'screen.png')
  run('screencapture', '-x', file)
  return readFileSync(file)
}
