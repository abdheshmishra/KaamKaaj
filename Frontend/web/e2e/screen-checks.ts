import type { BrowserContext, Page, Route } from '@playwright/test'
import { expect } from './fixtures'
import type { Screen } from './screens'

// The size and state checks every screen must pass (Phase 5 for customers, Phase 6 for providers). Each returns a
// list of problems so one run reports every screen that fails, not just the first.

export const sizes = [
  { name: 'phone', width: 360, height: 780, menuAtBottom: true },
  { name: 'tablet', width: 768, height: 1024, menuAtBottom: true },
  { name: 'desktop', width: 1366, height: 768, menuAtBottom: false },
]

/** API calls that carry page data. The sign-in refresh is left alone so the person stays signed in. */
export const dataCalls = (url: URL) => url.pathname.startsWith('/api/v1/') && url.pathname !== '/api/v1/auth/refresh'

/**
 * Phone, tablet and desktop: the page shows its heading, nothing is wider than the screen, and the main menu sits at
 * the bottom on phones and tablets and at the top on wide screens. Full-page pictures go to e2e/.screens.
 */
export async function checkSizes(page: Page, screens: Screen[]) {
  const problems: string[] = []
  for (const size of sizes) {
    await page.setViewportSize({ width: size.width, height: size.height })
    for (const screen of screens) {
      await page.goto(screen.path)
      await expect(page.getByRole('heading', { level: 1 }).first(), `${size.name} ${screen.name}`).toBeVisible()
      await expect(page.getByRole('status').filter({ hasText: 'Loading' })).toHaveCount(0)

      const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth)
      if (overflow > 0) problems.push(`${size.name} ${screen.name}: ${overflow}px wider than the screen`)

      if (!screen.focus) {
        const menu = page.getByRole('navigation', { name: 'Main' }).filter({ visible: true })
        await expect(menu, `${size.name} ${screen.name}: one main menu`).toHaveCount(1)
        const box = (await menu.boundingBox())!
        const atBottom = box.y > size.height / 2
        if (atBottom !== size.menuAtBottom) problems.push(`${size.name} ${screen.name}: menu at the wrong edge`)
      }

      await page.screenshot({ path: `e2e/.screens/${size.name}-${screen.name}.png`, fullPage: true })
    }
  }
  return problems
}

/** With every data call slowed down, each page shows a loading state, then its content. */
export async function checkLoading(page: Page, screens: Screen[]) {
  const problems: string[] = []
  await page.route(dataCalls, async (route: Route) => {
    await new Promise((r) => setTimeout(r, 1500))
    await route.fallback()
  })
  for (const screen of screens.filter((s) => !s.noData)) {
    await page.goto(screen.path)
    const loading = page.getByRole('status').filter({ hasText: 'Loading' }).first()
    const shown = await loading.waitFor({ timeout: 1400 }).then(() => true, () => false)
    if (!shown) problems.push(`${screen.name}: no loading state`)
    // Every call is 1.5s slower here and some pages make two or three in a row, so allow more than the usual 10s.
    await expect(page.getByRole('heading', { level: 1 }).first(), screen.name).toBeVisible({ timeout: 20_000 })
  }
  await page.unrouteAll()
  return problems
}

/** When the server fails, each page shows an error with its reference and a "Try again" that works. */
export async function checkErrors(page: Page, screens: Screen[]) {
  const problems: string[] = []
  for (const screen of screens.filter((s) => !s.noData)) {
    await page.unrouteAll()
    await page.route(dataCalls, (route: Route) => route.fulfill({
      status: 500,
      contentType: 'application/problem+json',
      body: JSON.stringify({ title: 'Test failure', status: 500, code: 'INTERNAL', traceId: 'e2e-trace-500' }),
    }))
    await page.goto(screen.path)
    const error = page.getByRole('alert').filter({ hasText: /Something went wrong|couldn't reach|Please try again/ }).first()
    const shown = await error.waitFor({ timeout: 15_000 }).then(() => true, () => false)
    if (!shown) { problems.push(`${screen.name}: no error shown`); continue }
    if (!(await page.getByText('e2e-trace-500').first().isVisible())) problems.push(`${screen.name}: no reference`)

    // "Try again" works once the server is back. A page with several parts has one per part.
    await page.unrouteAll()
    const retry = page.getByRole('button', { name: 'Try again' })
    if (await retry.count() === 0) { problems.push(`${screen.name}: no Try again button`); continue }
    for (let i = 0; i < 5 && await retry.count() > 0; i++) {
      await retry.first().click({ timeout: 3000 }).catch(() => undefined) // it may vanish as its part reloads
      await page.waitForLoadState('networkidle', { timeout: 5000 }).catch(() => undefined)
    }
    await expect(page.getByText('e2e-trace-500'), `${screen.name}: error gone after Try again`).toHaveCount(0)
  }
  await page.unrouteAll()
  return problems
}

/** Going offline on any page shows the offline notice, and it goes away when the connection is back. */
export async function checkOffline(page: Page, context: BrowserContext, screens: Screen[]) {
  const problems: string[] = []
  for (const screen of screens) {
    await page.goto(screen.path)
    await expect(page.getByRole('heading', { level: 1 }).first(), screen.name).toBeVisible()
    await context.setOffline(true)
    const banner = page.getByRole('status').filter({ hasText: "You're offline" })
    if (!(await banner.waitFor({ timeout: 5000 }).then(() => true, () => false))) problems.push(`${screen.name}: no offline notice`)
    await context.setOffline(false)
    await expect(banner).toHaveCount(0)
  }
  return problems
}
