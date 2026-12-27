/** How the app is opened on each system. What comes back can add a task, find it again, show a picture and close. */
import { execFileSync, spawn } from 'node:child_process'
import { once } from 'node:events'
import { connectToDevTools, connectToWebDriver, PORT } from './page.mjs'
import { withRemoteControl } from './tv.mjs'
import { takePictureOfMac, withScreenReader } from './mac.mjs'
import { adb, run, until } from './tools.mjs'

const APP = 'io.github.edapekdurlanp.daywell'

const windows = {
  async open(program) {
    const env = { ...process.env, WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS: `--remote-debugging-port=${PORT}` }
    const app = spawn(program, { env, stdio: 'inherit' })
    const page = await connectToDevTools()

    async function close() {
      page.disconnect()
      app.kill()
      await once(app, 'exit')
    }

    return { ...page, close }
  },
}

const macos = {
  open(app) {
    run('open', app)

    async function close() {
      run('osascript', '-e', 'quit app "DayWell"')
      await until('the app to end', () => run('ps', '-axco', 'command').split('\n').every((name) => name !== 'daywell'))
    }

    return { ...withScreenReader('daywell'), picture: takePictureOfMac, close }
  },
}

const linux = {
  prepare() {
    const driver = spawn('WebKitWebDriver', [`--port=${PORT}`], { env: { ...process.env, TAURI_WEBVIEW_AUTOMATION: 'true' }, stdio: 'inherit' })
    driver.unref()
    return () => driver.kill()
  },

  async open(program) {
    const page = await connectToWebDriver({ 'webkitgtk:browserOptions': { binary: program, args: [] } })
    return { ...page, close: page.disconnect }
  },
}

function installOnAndroid(apk) {
  adb('install', '-r', apk)
  adb('shell', 'cmd', 'connectivity', 'airplane-mode', 'enable')
  return () => console.log(adb('logcat', '-d', '-b', 'crash'))
}

/** Opens the app the way the home screen does. */
const openOnAndroid = (launcher) => adb('shell', 'am', 'start', '-a', 'android.intent.action.MAIN', '-c', `android.intent.category.${launcher}`, '-p', APP)
const closeOnAndroid = () => adb('shell', 'am', 'force-stop', APP)
const takePictureOfAndroid = () => execFileSync('adb', ['exec-out', 'screencap', '-p'], { maxBuffer: 50_000_000 })

const android = {
  prepare: installOnAndroid,

  async open() {
    openOnAndroid('LAUNCHER')
    const id = await until('the app', () => adb('shell', 'pidof', APP))
    adb('forward', `tcp:${PORT}`, `localabstract:webview_devtools_remote_${id}`)
    const page = await connectToDevTools()

    function close() {
      page.disconnect()
      closeOnAndroid()
    }

    return { ...page, picture: takePictureOfAndroid, close }
  },
}

const tv = {
  prepare: installOnAndroid,

  open() {
    openOnAndroid('LEANBACK_LAUNCHER')
    return { ...withRemoteControl(), picture: takePictureOfAndroid, close: closeOnAndroid }
  },
}

export const systems = { windows, macos, linux, android, tv }
