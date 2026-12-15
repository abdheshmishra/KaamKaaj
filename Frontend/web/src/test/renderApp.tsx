import { QueryClientProvider } from '@tanstack/react-query'
import { render } from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { session } from '../api/session'
import { createQueryClient } from '../app/queryClient'
import { routes } from '../app/routes'

/** Renders the whole app at a path, signed in or out, with a fresh cache and no retries. */
export function renderApp(path: string, { signedIn = false, state }: { signedIn?: boolean; state?: unknown } = {}) {
  if (signedIn) session.signIn('access-1', '2099-01-01T00:00:00Z')
  else session.signOut()
  const queryClient = createQueryClient()
  queryClient.setDefaultOptions({ queries: { retry: false, staleTime: 0 } })
  const router = createMemoryRouter(routes, { initialEntries: [{ pathname: path.split('?')[0], search: path.includes('?') ? path.slice(path.indexOf('?')) : '', state }] })
  render(<QueryClientProvider client={queryClient}><RouterProvider router={router} /></QueryClientProvider>)
  return router
}
