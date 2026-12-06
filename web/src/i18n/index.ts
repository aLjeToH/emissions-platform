import i18n from 'i18next'
import { initReactI18next } from 'react-i18next'
import { en } from './en'
import { uk } from './uk'

export const languages = ['uk', 'en'] as const
export type Language = (typeof languages)[number]

const storageKey = 'emissions.language'

function savedLanguage(): Language {
  const saved = typeof localStorage === 'undefined' ? null : localStorage.getItem(storageKey)
  return saved === 'en' ? 'en' : 'uk'
}

void i18n.use(initReactI18next).init({
  resources: { uk: { translation: uk }, en: { translation: en } },
  lng: savedLanguage(),
  fallbackLng: 'uk',
  interpolation: { escapeValue: false }, // React escapes values itself
})

/** Switches the UI language and remembers the choice for the next visit. */
export function setLanguage(language: Language) {
  localStorage.setItem(storageKey, language)
  void i18n.changeLanguage(language)
}

/** Keeps <html lang> and the browser tab title in the current language. */
function syncDocument() {
  if (typeof document === 'undefined') return
  document.documentElement.lang = i18n.language
  document.title = i18n.t('app.title')
}

syncDocument()
i18n.on('languageChanged', syncDocument)

export default i18n
