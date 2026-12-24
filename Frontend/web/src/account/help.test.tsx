import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { fakeApi } from '../test/fakeApi'
import { renderApp } from '../test/renderApp'

afterEach(() => {
  vi.unstubAllGlobals()
  vi.restoreAllMocks()
})

describe('Help & policies (D-130)', () => {
  it('shows the owner\'s text with headings, lists and the version', async () => {
    fakeApi({
      'GET /legal/terms': {
        body: { document: 'terms', version: '2027.1', language: 'en',
          text: '# Using the service\n\nBook only real jobs.\nBe on time.\n\n- Pay what you agreed\n- Be kind\n\n<b>not bold</b>' },
      },
    })
    renderApp('/help/terms')

    expect(await screen.findByRole('heading', { name: 'Using the service' })).toBeInTheDocument()
    expect(screen.getByText('Version 2027.1')).toBeInTheDocument()
    expect(screen.getByText('Book only real jobs. Be on time.')).toBeInTheDocument()
    expect(screen.getByRole('list')).toHaveTextContent('Pay what you agreedBe kind')
    expect(screen.getByText('<b>not bold</b>')).toBeInTheDocument()
  })

  it('says the text is being prepared while the owner\'s text is not in', async () => {
    fakeApi({ 'GET /legal/provider-agreement': { body: { document: 'provider-agreement', version: 'draft-1', language: 'en', text: null } } })
    renderApp('/help/provider-agreement')

    expect(await screen.findByRole('heading', { name: 'Provider agreement' })).toBeInTheDocument()
    expect(await screen.findByText(/being prepared/)).toBeInTheDocument()
  })

  it('lists the three documents and support on the help page', async () => {
    fakeApi({ 'GET /legal/privacy': { body: { document: 'privacy', version: '2027.1', language: 'en', text: 'We keep little.' } } })
    const user = userEvent.setup()
    renderApp('/help')

    expect(await screen.findByRole('link', { name: 'Terms of service' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Provider agreement' })).toBeInTheDocument()
    await user.click(screen.getByRole('link', { name: 'Privacy policy' }))
    expect(await screen.findByText('We keep little.')).toBeInTheDocument()
  })
})
