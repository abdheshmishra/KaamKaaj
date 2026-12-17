import '@testing-library/jest-dom/vitest'
import { cleanup, configure } from '@testing-library/react'
import { afterEach } from 'vitest'
import { i18n } from '../i18n'

// Pages that load on demand can take more than the default second on a cold first run.
configure({ asyncUtilTimeout: 3000 })

afterEach(async () => {
  cleanup()
  await i18n.changeLanguage('en')
})

// jsdom has no scrolling; pages that scroll to the top on a new step would log "not implemented".
window.scrollTo = () => {}
