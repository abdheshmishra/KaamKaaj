import { describe, expect, it } from 'vitest'
import en from './en.json'
import ne from './ne.json'
import { i18n, localDigits, westernDigits } from '.'

function keys(value: object, prefix = ''): string[] {
  return Object.entries(value).flatMap(([key, child]) =>
    typeof child === 'object' && child !== null ? keys(child, `${prefix}${key}.`) : [`${prefix}${key}`],
  )
}

describe('translations', () => {
  it('English and Nepali have exactly the same keys', () => {
    expect(keys(ne).sort()).toEqual(keys(en).sort())
  })

  it('switching language changes the text and the page language', async () => {
    await i18n.changeLanguage('ne')
    expect(i18n.t('nav.home')).toBe('गृहपृष्ठ')
    expect(document.documentElement.lang).toBe('ne')
    expect(localStorage.getItem('wm.language')).toBe('ne')
  })
})

describe('digits', () => {
  it('shows Devanagari digits only in Nepali mode', () => {
    expect(localDigits('Rs 1,250', 'ne')).toBe('Rs १,२५०')
    expect(localDigits(1250, 'en')).toBe('1250')
  })

  it('accepts Devanagari digits typed by the user', () => {
    expect(westernDigits('९८४१२३४५६७')).toBe('9841234567')
    expect(westernDigits('98४1')).toBe('9841')
  })
})
