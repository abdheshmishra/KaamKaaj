import { test, expect, type Page } from '@playwright/test'

// NFR-PERF-002: the customer website's first screen is usable within 3 s on a mid-range phone on 4G (D-127).
// "Usable" means the search box can be typed in and the service categories are shown (they come from the API).
// The phone: Chrome's 4× slower processor. The network: 4G as the Lighthouse mobile test models it
// (150 ms round trip, 1.6 Mbit/s down, 750 kbit/s up). The time counts from the start of the visit, nothing cached.
const limitMs = 3000
const fourG = { offline: false, latency: 150, downloadThroughput: (1.6 * 1024 * 1024) / 8, uploadThroughput: (750 * 1024) / 8 }

async function slowPhone(page: Page) {
  const cdp = await page.context().newCDPSession(page)
  await cdp.send('Network.enable')
  await cdp.send('Network.setCacheDisabled', { cacheDisabled: true })
  await cdp.send('Network.emulateNetworkConditions', fourG)
  await cdp.send('Emulation.setCPUThrottlingRate', { rate: 4 })
  return cdp
}

async function timeFirstScreen(page: Page) {
  const started = Date.now()
  await page.goto('/', { waitUntil: 'commit' })
  await expect(page.getByRole('searchbox')).toBeEnabled({ timeout: 15_000 })
  await expect(page.getByRole('link', { name: /\(sample\)/ }).first()).toBeVisible({ timeout: 15_000 })
  const usableMs = Date.now() - started
  const paint = await page.evaluate(() =>
    performance.getEntriesByName('first-contentful-paint')[0]?.startTime ?? null)
  const bytes = await page.evaluate(() =>
    performance.getEntriesByType('resource').reduce((sum, r) => sum + (r as PerformanceResourceTiming).transferSize, 0)
    + ((performance.getEntriesByType('navigation')[0] as PerformanceNavigationTiming | undefined)?.transferSize ?? 0))
  return { usableMs, firstPaintMs: paint === null ? null : Math.round(paint), kilobytes: Math.round(bytes / 1024) }
}

test('a new visitor can use the first screen within 3 s on a mid-range phone on 4G', async ({ page }) => {
  await slowPhone(page)
  const runs = []
  for (let i = 0; i < 3; i++) {
    await page.context().clearCookies()
    runs.push(await timeFirstScreen(page))
    await page.goto('about:blank')
  }
  const slowest = Math.max(...runs.map((r) => r.usableMs))
  console.log(`First screen on 4G + 4× slower processor: ${JSON.stringify(runs)}; slowest ${slowest} ms`)
  expect(slowest).toBeLessThan(limitMs)
})
