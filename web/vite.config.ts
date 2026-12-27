import react from '@vitejs/plugin-react'
import { defineConfig } from 'vitest/config'

export default defineConfig({
  plugins: [react()],
  server: {
    // In production the API serves the web app. During development it is the other way round.
    proxy: { '/api': 'http://localhost:5114' },
  },
  build: {
    // The content security policy of the server allows no fonts from data: addresses.
    assetsInlineLimit: 0,
    // three.js is a file of its own, loaded after the page is on the screen. It cannot be made smaller.
    chunkSizeWarningLimit: 600,
    // The licenses of the packages in these files ask to be passed on with them.
    license: { fileName: 'licenses.md' },
  },
  test: { environment: 'node' },
})
