import i18next from 'i18next'
import { initReactI18next } from 'react-i18next'
import en from './en.json'
import ne from './ne.json'

/** UI languages (FR-LOC-001). English is the fallback for any missing Nepali text. */
export const languages = ['en', 'ne'] as const
export type Language = (typeof languages)[number]

const storageKey = 'wm.language'

function savedLanguage(): Language {
  try {
    const value = localStorage.getItem(storageKey)
    return value === 'ne' ? 'ne' : 'en'
  } catch {
    return 'en'
  }
}

export const i18n = i18next.createInstance()

void i18n.use(initReactI18next).init({
  resources: { en: { translation: en }, ne: { translation: ne } },
  lng: savedLanguage(),
  fallbackLng: 'en',
  interpolation: { escapeValue: false }, // React already escapes text.
  initAsync: false, // Resources are bundled, so start synchronously.
})

function applyToDocument(language: string) {
  document.documentElement.lang = language
}

applyToDocument(i18n.language)
i18n.on('languageChanged', (language) => {
  applyToDocument(language)
  try {
    localStorage.setItem(storageKey, language)
  } catch {
    // Private browsing can block storage; the choice then lasts for this visit only.
  }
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
