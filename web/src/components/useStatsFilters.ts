import { useSearchParams } from 'react-router'
import { useYears } from '../api/reference'

export interface StatsFilterValues {
  year: number | undefined
  pollutant: string
  country: string // '' = all countries
}

/**
 * Filters live in the URL (?year=2022&pollutant=CO2&country=PL), so a view can be
 * bookmarked or shared and the Back button works.
 */
export function useStatsFilters() {
  const [params, setParams] = useSearchParams()
  const years = useYears().data ?? []

  const values: StatsFilterValues = {
    year: Number(params.get('year')) || years.at(-1),
    pollutant: params.get('pollutant') ?? 'CO2',
    country: params.get('country') ?? '',
  }

  const update = (changes: Partial<StatsFilterValues>) => {
    const next = { ...values, ...changes }
    setParams(
      (current) => {
        const result = new URLSearchParams(current)
        result.set('year', String(next.year ?? ''))
        result.set('pollutant', next.pollutant)
        if (next.country) result.set('country', next.country)
        else result.delete('country')
        return result
      },
      { replace: true },
    )
  }

  return { values, update, years }
}
