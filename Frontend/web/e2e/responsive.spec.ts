import { test, expect } from './fixtures'
import { checkSizes } from './screen-checks'
import { customerScreens } from './screens'

// Phase 5 exit rule "responsive mobile / desktop": every customer screen at phone, tablet and desktop size
// (the checks are in screen-checks.ts; provider screens are in provider-screens.spec.ts).
test('every customer screen fits phone, tablet and desktop', async ({ page }) => {
  test.setTimeout(240_000)
  expect(await checkSizes(page, await customerScreens(page))).toEqual([])
})
