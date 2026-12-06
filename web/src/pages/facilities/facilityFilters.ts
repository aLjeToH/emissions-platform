/** Filters of the facility table, kept in the URL: /facilities?search=orlen&country=PL&sort=-name&page=2 */
export interface FacilityFilters {
  search: string
  country: string
  sector: string
  pollutant: string
  sort: string
  page: number // 1-based, like the API
  pageSize: number
}

export const pageSizes = [10, 25, 50, 100]
const defaults: FacilityFilters = { search: '', country: '', sector: '', pollutant: '', sort: 'name', page: 1, pageSize: 25 }

export function parseFacilityFilters(params: URLSearchParams): FacilityFilters {
  const page = Number(params.get('page'))
  const pageSize = Number(params.get('pageSize'))
  return {
    search: params.get('search') ?? defaults.search,
    country: params.get('country') ?? defaults.country,
    sector: params.get('sector') ?? defaults.sector,
    pollutant: params.get('pollutant') ?? defaults.pollutant,
    sort: params.get('sort') ?? defaults.sort,
    page: Number.isInteger(page) && page > 0 ? page : defaults.page,
    pageSize: pageSizes.includes(pageSize) ? pageSize : defaults.pageSize,
  }
}

/** Only non-default values go to the URL, so links stay short. */
export function toSearchParams(filters: FacilityFilters): URLSearchParams {
  const params = new URLSearchParams()
  for (const key of Object.keys(defaults) as (keyof FacilityFilters)[]) {
    if (filters[key] !== defaults[key]) params.set(key, String(filters[key]))
  }
  return params
}

/** "name" → "-name" → "name"; another column starts ascending. */
export function nextSort(current: string, column: string): string {
  return current === column ? `-${column}` : column
}
