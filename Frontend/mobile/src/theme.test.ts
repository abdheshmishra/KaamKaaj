import { readFileSync } from 'fs'
import { join } from 'path'
import { color, radius, space, tint } from './theme'

// The app and the website must show the same colours (design system §2). This reads the web's tokens.css and
// compares every value the app also has.
const css = readFileSync(join(__dirname, '../../web/src/styles/tokens.css'), 'utf8')
const cssValue = (name: string) => css.match(new RegExp(`--${name}:\\s*([^;]+);`))?.[1].trim().toLowerCase()
const kebab = (name: string) => name.replace(/[A-Z]/g, (c) => `-${c.toLowerCase()}`)

describe('theme matches the web design tokens', () => {
  it.each(Object.entries(color))('color.%s', (name, value) => {
    expect(cssValue(`color-${kebab(name)}`)).toBe(value)
  })

  it.each(tint.map((t, i) => [i + 1, t] as const))('tint %i', (n, t) => {
    expect(cssValue(`tint-${n}-bg`)).toBe(t.bg)
    expect(cssValue(`tint-${n}-fg`)).toBe(t.fg)
  })

  it('spacing and radius', () => {
    for (const [k, v] of Object.entries(space)) expect(cssValue(`space-${k}`)).toBe(`${v}px`)
    for (const k of ['sm', 'md', 'lg'] as const) expect(cssValue(`radius-${k}`)).toBe(`${radius[k]}px`)
  })
})
