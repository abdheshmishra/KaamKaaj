import { QueryClientProvider } from '@tanstack/react-query'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { describe, expect, it } from 'vitest'
import { session } from '../api/session'
import { createQueryClient } from './queryClient'
import { routes } from './routes'

function renderAt(path: string) {
  const router = createMemoryRouter(routes, { initialEntries: [path] })
  render(
    <QueryClientProvider client={createQueryClient()}>
      <RouterProvider router={router} />
    </QueryClientProvider>,
  )
  return router
}

describe('app shell', () => {
  it('shows the home page with the three customer tabs', () => {
    renderAt('/')
    expect(screen.getByRole('heading', { level: 1, name: 'Find help at home' })).toBeInTheDocument()
    // Top and bottom navigation both exist in the page; CSS shows only one at a time (the test screen is narrow).
    expect(screen.getAllByRole('navigation', { name: 'Main' })).toHaveLength(1)
    expect(document.querySelectorAll('nav[aria-label="Main"]')).toHaveLength(2)
    expect(screen.getAllByRole('link', { name: /^(Home|Bookings|Account)$/ }).map((a) => a.textContent))
      .toEqual(['Home', 'Bookings', 'Account'])
  })

  it('marks the current tab and moves between pages', async () => {
    session.signOut()
    const router = renderAt('/')
    await userEvent.click(screen.getAllByRole('link', { name: 'Account' })[0])
    expect(router.state.location.pathname).toBe('/account')
    expect(screen.getAllByRole('link', { name: 'Account' })[0]).toHaveAttribute('aria-current', 'page')
    expect(screen.getByText('Sign in to see your bookings and account.')).toBeInTheDocument()
  })

  it('switches the whole page to Nepali', async () => {
    renderAt('/')
    await userEvent.selectOptions(screen.getByLabelText('Language'), 'ne')
    expect(screen.getByRole('heading', { level: 1, name: 'घरमै सहयोग पाउनुहोस्' })).toBeInTheDocument()
    expect(document.documentElement.lang).toBe('ne')
  })

  it('shows "couldn\'t find this" for an unknown address', () => {
    renderAt('/no-such-page')
    expect(screen.getByRole('alert')).toHaveTextContent("We couldn't find this")
  })

  it('shows the offline banner when the connection drops', async () => {
    renderAt('/')
    Object.defineProperty(navigator, 'onLine', { configurable: true, get: () => false })
    window.dispatchEvent(new Event('offline'))
    expect(await screen.findByText(/You're offline/)).toBeInTheDocument()
    Object.defineProperty(navigator, 'onLine', { configurable: true, get: () => true })
    window.dispatchEvent(new Event('online'))
  })
})
