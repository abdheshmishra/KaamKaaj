import '@testing-library/jest-dom/vitest'
import { cleanup, configure } from '@testing-library/react'
import { afterEach, vi } from 'vitest'
import { i18n } from '../i18n'
import { resetLive } from '../realtime/live'
import { fakeHub } from './fakeHub'

// No real live-update connection in tests: a fake the tests can drive (fakeHub.emit).
vi.mock('../realtime/hub', async (original) => ({
  ...(await original<typeof import('../realtime/hub')>()),
  createHub: (await import('./fakeHub')).createFakeHub,
}))

// Pages that load on demand can take more than the default second on a cold first run.
configure({ asyncUtilTimeout: 3000 })

afterEach(async () => {
  cleanup()
  resetLive()
  fakeHub.reset()
  await i18n.changeLanguage('en')
})

// jsdom has no scrolling; pages that scroll to the top on a new step would log "not implemented".
window.scrollTo = () => {}
