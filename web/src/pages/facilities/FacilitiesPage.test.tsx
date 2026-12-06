import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes, useLocation } from 'react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { FacilitiesPage } from './FacilitiesPage'
import { nextSort, parseFacilityFilters, toSearchParams } from './facilityFilters'

const get = vi.fn()

vi.mock('../../api/client', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../../api/client')>()),
  api: { GET: (...args: unknown[]) => get(...args) },
}))

const facility = { id: 88920, name: 'Elektrownia Bełchatów', countryName: 'Poland', city: 'Rogowiec', sectorCode: '1', activityCode: '1(c)' }

function fakeApi(path: string) {
  if (path === '/api/v1/facilities') return Promise.resolve({ data: { items: [facility], page: 1, pageSize: 25, totalCount: 1 } })
  if (path === '/api/v1/countries') return Promise.resolve({ data: [{ code: 'PL', name: 'Poland' }] })
  return Promise.resolve({ data: [] })
}

/** Shows the current URL, so the test can check that filters are written there. */
function LocationProbe() {
  const location = useLocation()
  return <div data-testid="location">{location.pathname + location.search}</div>
}

function renderAt(url: string) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={[url]}>
        <Routes>
          <Route path="/facilities" element={<FacilitiesPage />} />
        </Routes>
        <LocationProbe />
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

/** Query parameters of the last /facilities request. */
function lastFacilityQuery() {
  const calls = get.mock.calls.filter(([path]) => path === '/api/v1/facilities')
  const last = calls.at(-1)?.[1] as { params: { query: Record<string, unknown> } } | undefined
  return last?.params.query
}

describe('FacilitiesPage', () => {
  beforeEach(() => {
    get.mockReset()
    get.mockImplementation(fakeApi)
  })

  it('sends the filters from the URL to the API and shows the rows', async () => {
    renderAt('/facilities?country=PL&sort=-name&page=2')

    expect(await screen.findByRole('link', { name: 'Elektrownia Bełchatów' })).toHaveAttribute('href', '/facilities/88920')
    expect(lastFacilityQuery()).toMatchObject({ Country: 'PL', Sort: '-name', Page: 2, PageSize: 25 })
  })

  it('writes the search to the URL after typing and goes back to page 1', async () => {
    renderAt('/facilities?page=3')

    await userEvent.type(screen.getByLabelText('Пошук за назвою'), 'orlen')

    await waitFor(() => expect(screen.getByTestId('location')).toHaveTextContent('/facilities?search=orlen'))
    await waitFor(() => expect(lastFacilityQuery()).toMatchObject({ Search: 'orlen', Page: 1 }))
  })

  it('toggles sorting by clicking the column header', async () => {
    renderAt('/facilities')

    await userEvent.click(await screen.findByRole('button', { name: 'Назва' }))

    await waitFor(() => expect(screen.getByTestId('location')).toHaveTextContent('/facilities?sort=-name'))
  })
})

describe('facility filters in the URL', () => {
  it('ignores invalid paging values', () => {
    const filters = parseFacilityFilters(new URLSearchParams('page=-4&pageSize=7'))
    expect(filters.page).toBe(1)
    expect(filters.pageSize).toBe(25)
  })

  it('keeps only non-default values in the URL', () => {
    const filters = parseFacilityFilters(new URLSearchParams('country=AT'))
    expect(toSearchParams(filters).toString()).toBe('country=AT')
  })

  it('switches the sort direction on the same column only', () => {
    expect(nextSort('name', 'name')).toBe('-name')
    expect(nextSort('-name', 'name')).toBe('name')
    expect(nextSort('-name', 'country')).toBe('country')
  })
})
