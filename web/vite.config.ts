import react from '@vitejs/plugin-react'
import { defineConfig } from 'vitest/config'
import { offline } from './build/engine.ts'

export default defineConfig({
  plugins: [react(), offline({ engine: 'engine', serviceWorker: 'build/service-worker.js' })],
  server: {
    // In production the API serves the web app. During development it is the other way round.
    proxy: { '/api': 'http://localhost:5114' },
  },
  worker: {
    format: 'es',
    // Safari asks a service worker for the script of a worker only if it is in the folder the service worker looks after.
    rolldownOptions: { output: { entryFileNames: 'app/[name]-[hash].js' } },
  },
  build: {
    // The content security policy of the server allows no fonts from data: addresses.
    assetsInlineLimit: 0,
    // three.js is a file of its own, loaded after the page is on the screen. It cannot be made smaller.
    chunkSizeWarningLimit: 600,
    // The licenses of the packages in these files ask to be passed on with them.
    license: { fileName: 'licenses.md' },
  },
  // The engine is finished code, which must be tested as it is.
  test: { environment: 'node', server: { deps: { external: [/_framework/] } } },
})
