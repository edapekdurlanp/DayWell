/** Keeps the page of the app in the browser, so that it starts without a connection. An installed app has it anyway. */
export async function keepPage() {
  if (import.meta.env.PROD) {
    await navigator.serviceWorker?.register('/app/service-worker.js', { scope: '/app/' }).catch(console.warn)
  }
}
