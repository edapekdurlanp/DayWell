/**
 * Uses a finished app the way a person would who has no connection: plans a task, starts the app again and looks
 * whether the task is still there.
 *
 *   node try.mjs windows <program>
 *   node try.mjs macos <app>
 *   node try.mjs linux <program>
 *   node try.mjs android <apk>
 *   node try.mjs tv <apk>
 */
import { writeFileSync } from 'node:fs'
import { systems } from './systems.mjs'

const [name, file] = process.argv.slice(2)
const { prepare, open } = systems[name]
const cleanUp = await prepare?.(file)
const title = `Rapor yaz ${new Date().toLocaleTimeString('tr')}`
let app

const keepPicture = async (step) => writeFileSync(`${name}-${step}.png`, await app.picture())

try {
  app = await open(file)
  await app.addTask(title)
  await keepPicture('planned')
  await app.close()

  app = await open(file)
  await app.findTask(title)
  await keepPicture('remembered')
  console.log('The app plans without a connection and remembers it.')
} catch (error) {
  // If the app still answers, its picture tells more than the message.
  await keepPicture('failed').catch(() => undefined)
  throw error
} finally {
  await app?.close()
  await cleanUp?.()
}
