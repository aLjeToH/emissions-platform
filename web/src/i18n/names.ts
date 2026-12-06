import { useTranslation } from 'react-i18next'

/**
 * Names of reference data in the current language. The API gives English names; in Ukrainian the UI
 * looks the code up in its own dictionary and falls back to the API name (e.g. for activities).
 */
export function useNames() {
  const { t, i18n } = useTranslation()
  const ukrainian = i18n.language === 'uk'
  const lookup = (group: 'countries' | 'sectors', code: string | null | undefined, apiName: string | null | undefined) =>
    ukrainian && code ? t(`${group}.${code}`, { defaultValue: apiName ?? code }) : (apiName ?? code ?? '')

  return {
    country: (code: string | null | undefined, apiName?: string | null) => lookup('countries', code, apiName),
    sector: (code: string | null | undefined, apiName?: string | null) => lookup('sectors', code, apiName),
    priority: (rank: number | undefined, apiName?: string | null) =>
      rank === undefined ? (apiName ?? '') : t(`priority.${rank}`, { defaultValue: apiName ?? String(rank) }),
  }
}
