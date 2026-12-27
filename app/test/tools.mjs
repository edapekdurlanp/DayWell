import { execFileSync } from 'node:child_process'
import { setTimeout as sleep } from 'node:timers/promises'

const PATIENCE = 90_000

/** Asks again and again until there is an answer. */
export async function until(what, ask) {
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

export const run = (program, ...values) => execFileSync(program, values, { encoding: 'utf8' }).trim()

/** Tells a phone or a television what to do. */
export const adb = (...command) => run('adb', ...command)
