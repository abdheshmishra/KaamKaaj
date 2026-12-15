import { render, screen } from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../api/client'
import { ErrorState } from './States'

function renderError(error: unknown, onRetry?: () => void) {
  const router = createMemoryRouter([{ path: '/', element: <ErrorState error={error} onRetry={onRetry} /> }])
  render(<RouterProvider router={router} />)
}

describe('ErrorState', () => {
  it('shows the reference and a retry button for a server error', () => {
    const retry = vi.fn()
    renderError(new ApiError(500, 'INTERNAL', 'Boom', 'trace-42'), retry)
    expect(screen.getByText('trace-42')).toBeInTheDocument()
    screen.getByRole('button', { name: 'Try again' }).click()
    expect(retry).toHaveBeenCalledOnce()
  })

  it('never hints whether a forbidden record exists', () => {
    renderError(new ApiError(403, 'FORBIDDEN', 'Booking 123 belongs to someone else', 'trace-1'))
    expect(screen.getByRole('alert')).toHaveTextContent("You don't have access to this")
    expect(screen.queryByText(/Booking 123/)).not.toBeInTheDocument()
    expect(screen.queryByText('trace-1')).not.toBeInTheDocument()
  })
})
