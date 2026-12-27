import { QueryClientProvider } from '@tanstack/react-query'
import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import '@fontsource-variable/archivo/standard.css'
import './styles.css'
import { openAddress } from './address.ts'
import { queryClient } from './api/queryClient.ts'
import { App } from './App.tsx'
import { paintBackground } from './appearance/background.ts'
import { preferences } from './appearance/preferences.ts'
import { isApp, isInstalled } from './device/place.ts'
import { keepPage } from './device/serviceWorker.ts'
import { allowSound } from './sound/pageSound.ts'

const initialView = openAddress()
paintBackground(preferences().background)
allowSound()

if (isApp && !isInstalled) {
  void keepPage()
}

createRoot(document.getElementById('root') as HTMLElement).render(
  <StrictMode>
    <QueryClientProvider client={queryClient}>
      <App initialView={initialView} />
    </QueryClientProvider>
  </StrictMode>,
)
