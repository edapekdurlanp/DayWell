/** The page runs inside an app that was installed from a file. */
export const isInstalled = '__TAURI_INTERNALS__' in globalThis

const path = globalThis.location?.pathname ?? '/'

/**
 * The page is an app, so it keeps the calendar on the device and works without a connection. On the website this is
 * the page /app/, the one that a phone puts on its home screen.
 */
export const isApp = isInstalled || path === '/app' || path.startsWith('/app/')

/** Where the page starts, without anything that a link may have added. */
export const START = isApp && !isInstalled ? '/app/' : '/'

/** The page of an installed app comes with the app, so it has to know where the server is. VITE_SERVER is for trying things out. */
export const SERVER = isInstalled ? (import.meta.env.VITE_SERVER ?? 'https://daywell-py5k.onrender.com') : ''
