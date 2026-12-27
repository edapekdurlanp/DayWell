// Lets the page /app/ start without a connection. The build puts VERSION and FILES above these lines.
/* global VERSION, FILES */

const PAGE = '/app/'
const CACHE = `daywell-${VERSION}`

self.addEventListener('install', (event) => {
  // Everything or nothing: half an app would only be found out about without a connection. The hashes are there because
  // WebKit sometimes takes the first part of a file for all of it.
  const files = Object.entries(FILES).map(([address, integrity]) => new Request(address, { integrity }))
  event.waitUntil(caches.open(CACHE).then((cache) => cache.addAll([new Request(PAGE, { cache: 'reload' }), ...files])))
})

// A new version waits until the old one is closed everywhere, so a page never loses files that it still needs.
self.addEventListener('activate', (event) => {
  event.waitUntil(caches.keys().then((names) => Promise.all(names.filter((name) => name !== CACHE).map((name) => caches.delete(name)))))
})

self.addEventListener('fetch', (event) => {
  const { method, mode, url } = event.request
  const { origin, pathname } = new URL(url)

  if (method !== 'GET' || origin !== self.location.origin) {
    return
  }

  if (mode === 'navigate') {
    event.respondWith(fromCache(PAGE, event.request))
  } else if (pathname in FILES) {
    event.respondWith(fromCache(pathname, event.request))
  }
})

async function fromCache(address, request) {
  const cache = await caches.open(CACHE)
  return (await cache.match(address)) ?? fetch(request)
}
