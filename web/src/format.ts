import i18n from './i18n'

// Formatters are created once per language and reused.
const cache = new Map<string, { compact: Intl.NumberFormat; percent: Intl.NumberFormat; dateTime: Intl.DateTimeFormat }>()

function formatters() {
  const language = i18n.language === 'en' ? 'en-US' : 'uk-UA'
  let f = cache.get(language)
  if (!f) {
    f = {
      compact: new Intl.NumberFormat(language, { notation: 'compact', maximumFractionDigits: 1 }),
      percent: new Intl.NumberFormat(language, { maximumFractionDigits: 1 }),
      dateTime: new Intl.DateTimeFormat(language, { dateStyle: 'short', timeStyle: 'medium' }),
    }
    cache.set(language, f)
  }
  return f
}

/** Releases come in kilograms; people read tonnes better: 35 100 000 000 kg → "35,1 млн т" / "35.1M t". */
export function formatTonnes(kg: number | undefined): string {
  return `${formatters().compact.format((kg ?? 0) / 1000)} ${i18n.t('units.tonnes')}`
}

export function formatPercent(value: number | undefined): string {
  return `${formatters().percent.format(value ?? 0)} %`
}

export function formatDateTime(iso: string | null | undefined): string {
  return iso ? formatters().dateTime.format(new Date(iso)) : '—'
}

export function truncate(text: string, max: number): string {
  return text.length > max ? `${text.slice(0, max - 1)}…` : text
}
