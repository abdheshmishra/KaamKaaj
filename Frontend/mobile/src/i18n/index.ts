import i18next from 'i18next'
import { initReactI18next } from 'react-i18next'
import { storage } from '../lib/storage'
import en from './en.json'
import ne from './ne.json'

/** UI languages (FR-LOC-001). English is the fallback for any missing Nepali text. Texts are shared with the web. */
export const languages = ['en', 'ne'] as const
export type Language = (typeof languages)[number]

const storageKey = 'wm.language'

export const i18n = i18next.createInstance()

void i18n.use(initReactI18next).init({
  resources: { en: { translation: en }, ne: { translation: ne } },
  lng: 'en',
  fallbackLng: 'en',
  interpolation: { escapeValue: false },
  initAsync: false,
})

/** Called once on start: the language chosen last time on this phone. */
export async function loadSavedLanguage() {
  const saved = await storage.get(storageKey).catch(() => null)
  if (saved === 'ne' && i18n.language !== 'ne') await i18n.changeLanguage('ne')
}

i18n.on('languageChanged', (language) => {
  void storage.set(storageKey, language).catch(() => undefined)
})

const devanagariDigits = ['०', '१', '२', '३', '४', '५', '६', '७', '८', '९']

/** Shows Western digits as Devanagari digits in Nepali mode (DESIGN_SYSTEM §6). Text input accepts both. */
export function localDigits(text: string | number, language: string): string {
  const value = String(text)
  return language === 'ne' ? value.replace(/[0-9]/g, (d) => devanagariDigits[Number(d)]) : value
}

/** Turns Devanagari digits typed by the user into Western digits before sending them to the API. */
export function westernDigits(text: string): string {
  return text.replace(/[०-९]/g, (d) => String(devanagariDigits.indexOf(d)))
}
