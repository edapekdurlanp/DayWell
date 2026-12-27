/** Uses the app with nothing but the remote control of a television. */
import { adb, until } from './tools.mjs'

/** Controls whose middles are closer than this stand next to each other. */
const SAME_LINE = 40

const press = (key) => adb('shell', 'input', 'keyevent', `KEYCODE_${key}`)

/** Everything on the screen, the way a screen reader finds it. */
function look() {
  const nodes = adb('shell', 'rm -f /sdcard/screen.xml; uiautomator dump /sdcard/screen.xml > /dev/null; cat /sdcard/screen.xml')

  return [...nodes.matchAll(/<node ([^>]+)>/g)].map(([, node]) => {
    const get = (attribute) => node.match(` ${attribute}="([^"]*)"`)[1]
    const [left, top, right, bottom] = get('bounds').match(/\d+/g).map(Number)
    return {
      name: get('text') || get('content-desc'),
      isFocused: get('focused') === 'true',
      isChecked: get('checked') === 'true',
      x: (left + right) / 2,
      y: (top + bottom) / 2,
    }
  })
}

const see = (name) => until(`"${name}"`, () => look().find((thing) => thing.name.startsWith(name)))

/** Walks there with the arrows, first up or down to the right line and then along it, and presses the middle button. */
async function choose(name) {
  await until(`the way to "${name}"`, () => {
    const things = look()
    const goal = things.find((thing) => thing.name === name)
    const here = things.find((thing) => thing.isFocused) ?? { x: 0, y: 0 }

    if (goal && here.name !== name) {
      const isOnLine = Math.abs(goal.y - here.y) < SAME_LINE
      press(isOnLine ? (goal.x > here.x ? 'DPAD_RIGHT' : 'DPAD_LEFT') : goal.y > here.y ? 'DPAD_DOWN' : 'DPAD_UP')
    }

    return here.name === name
  })

  press('DPAD_CENTER')
}

export const withRemoteControl = () => ({
  async addTask(title) {
    await choose('İş ekle')

    // The keyboard opens by itself. As long as it is there, it keeps the arrows for itself.
    await until('the keyboard', () => adb('shell', 'dumpsys', 'input_method').includes('mInputShown=true'))
    adb('shell', 'input', 'text', title.replaceAll(' ', '%s'))
    press('BACK')

    // Here the middle button chooses. It must not send the form yet.
    await choose('Yüksek')
    await until('the priority', () => look().some((thing) => thing.name === 'Yüksek' && thing.isChecked))

    await choose('Ekle ve yerleştir')
    await see(`${title}, `)
  },

  async findTask(title) {
    await choose('İşler')
    await see(title)
  },
})
