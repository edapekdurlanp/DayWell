import { createHash } from 'node:crypto'
import { existsSync, readdirSync, readFileSync } from 'node:fs'
import { join } from 'node:path'
import type { Plugin } from 'vite'

const TYPES: Record<string, string> = { js: 'text/javascript', wasm: 'application/wasm' }

interface Paths {
  /** Where `npm run engine` puts what .NET has made from src/DayWell.Device. */
  engine: string
  serviceWorker: string
}

const LICENSES = ['LICENSE.TXT', 'THIRD-PARTY-NOTICES.TXT']

/**
 * Adds the calendar that apps keep on the device, and the service worker that lets the page start without a connection.
 * The address of the engine is import.meta.env.ENGINE.
 */
export function offline({ engine, serviceWorker }: Paths): Plugin {
  const framework = join(engine, 'wwwroot/_framework')
  const files = existsSync(framework) ? readdirSync(framework).filter((name) => /\.(js|wasm)$/.test(name)) : []
  const content = (name: string) => readFileSync(join(framework, name))

  // dotnet.js knows the hashes of all the others, so this name changes as soon as anything does.
  const folder = `assets/engine-${files.includes('dotnet.js') ? hash(content('dotnet.js')) : 'missing'}`

  return {
    name: 'offline',

    config: () => ({ define: { 'import.meta.env.ENGINE': JSON.stringify(`/${folder}/dotnet.js`) } }),

    configureServer({ middlewares, config }) {
      if (files.length === 0) {
        config.logger.warn('The engine for /app/ is missing. "npm run engine" builds it, which needs the .NET SDK.')
      }

      middlewares.use((request, response, next) => {
        // Vite adds "?import" to the address of a module.
        const name = files.find((file) => request.url?.split('?')[0] === `/${folder}/${file}`)

        if (!name) {
          return next()
        }

        response.setHeader('Content-Type', TYPES[name.split('.').at(-1) as string] as string)
        response.end(content(name))
      })
    },

    generateBundle: {
      // After Vite has added the page itself.
      order: 'post',
      handler(_options, bundle) {
        if (files.length === 0) {
          this.error('The engine is missing. Run "npm run engine" first, which needs the .NET SDK.')
        }

        for (const name of files) {
          this.emitFile({ type: 'asset', fileName: `${folder}/${name}`, source: content(name) })
        }

        const licenses = LICENSES.map((name) => readFileSync(join(engine, name), 'utf8')).join('\n\n')
        this.emitFile({ type: 'asset', fileName: 'licenses-dotnet.txt', source: licenses })

        const hashes = [
          ...Object.values(bundle)
            .filter(({ fileName }) => /^(app|assets)\//.test(fileName))
            .map((file) => [`/${file.fileName}`, integrity(file.type === 'asset' ? file.source : file.code)]),
          ...files.map((name) => [`/${folder}/${name}`, integrity(content(name))]),
        ].toSorted()

        // The page has no hash in its name, so its content decides as well whether this is a new version.
        const page = bundle['index.html']
        const version = hash(JSON.stringify([hashes, page?.type === 'asset' ? String(page.source) : '']))
        const head = `const VERSION = '${version}'\nconst FILES = ${JSON.stringify(Object.fromEntries(hashes), null, 2)}\n\n`
        this.emitFile({ type: 'asset', fileName: 'app/service-worker.js', source: head + readFileSync(serviceWorker, 'utf8') })
      },
    },
  }
}

const hash = (data: string | Buffer) => createHash('sha256').update(data).digest('hex').slice(0, 10)

/** What a browser can compare a file with after it has loaded it. */
const integrity = (data: string | Uint8Array) => `sha256-${createHash('sha256').update(data).digest('base64')}`
