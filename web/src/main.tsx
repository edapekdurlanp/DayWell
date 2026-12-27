import { QueryClientProvider } from '@tanstack/react-query'
import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import '@fontsource-variable/archivo/standard.css'
import './styles.css'
import { openAddress } from './address.ts'
import { queryClient } from './api/queryClient.ts'
import { App } from './App.tsx'

const initialView = openAddress()

createRoot(document.getElementById('root') as HTMLElement).render(
  <StrictMode>
    <QueryClientProvider client={queryClient}>
      <App initialView={initialView} />
    </QueryClientProvider>
  </StrictMode>,
)
