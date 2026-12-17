import { test, expect } from './fixtures'
import { customerScreens } from './screens'

// Phase 5 exit rule "responsive mobile / desktop": every customer screen at phone, tablet and desktop size.
// Checks: the page loads its heading, nothing is wider than the screen, and the main menu sits at the bottom on
// phones and tablets and at the top on wide screens. Full-page pictures go to e2e/.screens for a look.
const sizes = [
  { name: 'phone', width: 360, height: 780, menuAtBottom: true },
  { name: 'tablet', width: 768, height: 1024, menuAtBottom: true },
  { name: 'desktop', width: 1366, height: 768, menuAtBottom: false },
]

test('every customer screen fits phone, tablet and desktop', async ({ page }) => {
  test.setTimeout(240_000)
  const screens = await customerScreens(page)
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

  expect(problems).toEqual([])
})
