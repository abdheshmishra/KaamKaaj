import { QueryClientProvider } from '@tanstack/react-query'
import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { createBrowserRouter, RouterProvider } from 'react-router'
import { restoreSession } from './api/client'
import { createQueryClient } from './app/queryClient'
import { routes } from './app/routes'
import './i18n'
import './styles/global.css'

// The access token lives in memory, so after a reload the session is restored from the refresh cookie.
void restoreSession()

const router = createBrowserRouter(routes)
const queryClient = createQueryClient()

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <QueryClientProvider client={queryClient}>
      <RouterProvider router={router} />
    </QueryClientProvider>
  </StrictMode>,
)
