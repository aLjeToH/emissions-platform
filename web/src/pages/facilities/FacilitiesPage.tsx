import {
  Alert,
  Autocomplete,
  LinearProgress,
  MenuItem,
  Paper,
  Stack,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TablePagination,
  TableRow,
  TableSortLabel,
  TextField,
  Typography,
} from '@mui/material'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { useEffect, useState } from 'react'
import { Link as RouterLink, useSearchParams } from 'react-router'
import { api, unwrap } from '../../api/client'
import { useCountries, usePollutants, useSectors } from '../../api/reference'
import { truncate } from '../../format'
import { useDebounced } from '../../hooks/useDebounced'
import { useNames } from '../../i18n/names'
import { nextSort, pageSizes, parseFacilityFilters, toSearchParams, type FacilityFilters } from './facilityFilters'

const sortableColumns = [
  { key: 'id', label: 'ID' },
  { key: 'name', label: 'facilities.name' },
  { key: 'country', label: 'common.country' },
] as const

export function FacilitiesPage() {
  const { t } = useTranslation()
  const names = useNames()
  const [params, setParams] = useSearchParams()
  const filters = parseFacilityFilters(params)
  const countries = useCountries().data ?? []
  const sectors = useSectors().data ?? []
  const pollutants = usePollutants().data ?? []

  // Any filter change goes back to page 1; paging itself keeps the filters.
  const update = (changes: Partial<FacilityFilters>) =>
    setParams(toSearchParams({ ...filters, page: 1, ...changes }), { replace: true })

  // The search box updates the URL only after the user stops typing.
  const [searchText, setSearchText] = useState(filters.search)
  const debouncedSearch = useDebounced(searchText)
  useEffect(() => {
    if (debouncedSearch !== filters.search) update({ search: debouncedSearch })
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [debouncedSearch])

  const query = useQuery({
    queryKey: ['facilities', filters],
    queryFn: () =>
      unwrap(
        api.GET('/api/v1/facilities', {
          params: {
            query: {
              Search: filters.search || undefined,
              Country: filters.country || undefined,
              Sector: filters.sector || undefined,
              Pollutant: filters.pollutant || undefined,
              Sort: filters.sort,
              Page: filters.page,
              PageSize: filters.pageSize,
            },
          },
        }),
      ),
    placeholderData: keepPreviousData, // keep the old page visible while the next one loads
  })

  const rows = query.data?.items ?? []
  const sortColumn = filters.sort.replace('-', '')
  const sortDirection = filters.sort.startsWith('-') ? 'desc' : 'asc'

  return (
    <>
      <Typography variant="h4" gutterBottom>
        {t('facilities.title')}
      </Typography>

      <Stack direction={{ xs: 'column', md: 'row' }} spacing={2} sx={{ mb: 2 }}>
        <TextField
          label={t('facilities.search')}
          value={searchText}
          onChange={(e) => setSearchText(e.target.value)}
          sx={{ minWidth: 260 }}
        />
        <TextField
          select
          label={t('common.country')}
          value={filters.country}
          onChange={(e) => update({ country: e.target.value })}
          slotProps={{ inputLabel: { shrink: true }, select: { displayEmpty: true } }}
          sx={{ minWidth: 180 }}
        >
          <MenuItem value="">{t('common.allCountries')}</MenuItem>
          {countries.map((c) => (
            <MenuItem key={c.code} value={c.code ?? ''}>
              {names.country(c.code, c.name)}
            </MenuItem>
          ))}
        </TextField>
        <TextField
          select
          label={t('common.sector')}
          value={filters.sector}
          onChange={(e) => update({ sector: e.target.value })}
          slotProps={{ inputLabel: { shrink: true }, select: { displayEmpty: true } }}
          sx={{ minWidth: 220 }}
        >
          <MenuItem value="">{t('common.allSectors')}</MenuItem>
          {sectors.map((s) => (
            <MenuItem key={s.code} value={s.code ?? ''}>
              {s.code}. {names.sector(s.code, s.name)}
            </MenuItem>
          ))}
        </TextField>
        <Autocomplete
          options={pollutants}
          value={pollutants.find((p) => p.code === filters.pollutant) ?? null}
          onChange={(_, option) => update({ pollutant: option?.code ?? '' })}
          getOptionLabel={(option) => option.name ?? option.code ?? ''}
          isOptionEqualToValue={(a, b) => a.code === b.code}
          renderInput={(p) => <TextField {...p} label={t('facilities.reportsPollutant')} />}
          sx={{ minWidth: 280 }}
        />
      </Stack>

      {query.error && <Alert severity="error">{query.error.message}</Alert>}

      <Paper>
        {query.isFetching && <LinearProgress />}
        <TableContainer>
          <Table size="small">
            <TableHead>
              <TableRow>
                {sortableColumns.map((column) => (
                  <TableCell key={column.key} sortDirection={sortColumn === column.key ? sortDirection : false}>
                    <TableSortLabel
                      active={sortColumn === column.key}
                      direction={sortColumn === column.key ? sortDirection : 'asc'}
                      onClick={() => update({ sort: nextSort(filters.sort, column.key) })}
                    >
                      {column.key === 'id' ? column.label : t(column.label)}
                    </TableSortLabel>
                  </TableCell>
                ))}
                <TableCell>{t('facilities.city')}</TableCell>
                <TableCell>{t('common.sector')}</TableCell>
                <TableCell>{t('facilities.activity')}</TableCell>
              </TableRow>
            </TableHead>
            <TableBody>
              {rows.map((f) => (
                <TableRow key={f.id} hover>
                  <TableCell>{f.id}</TableCell>
                  <TableCell>
                    <RouterLink to={`/facilities/${f.id}`}>{f.name || t('common.noName')}</RouterLink>
                  </TableCell>
                  <TableCell>{names.country(f.countryCode, f.countryName)}</TableCell>
                  <TableCell>{f.city}</TableCell>
                  <TableCell>{names.sector(f.sectorCode, sectors.find((s) => s.code === f.sectorCode)?.name)}</TableCell>
                  <TableCell title={f.activityName ?? undefined}>
                    {f.activityCode}. {truncate(f.activityName ?? '', 70)}
                  </TableCell>
                </TableRow>
              ))}
              {!query.isLoading && rows.length === 0 && (
                <TableRow>
                  <TableCell colSpan={6}>{t('facilities.nothingFound')}</TableCell>
                </TableRow>
              )}
            </TableBody>
          </Table>
        </TableContainer>
        <TablePagination
          component="div"
          count={query.data?.totalCount ?? 0}
          page={filters.page - 1}
          rowsPerPage={filters.pageSize}
          rowsPerPageOptions={pageSizes}
          onPageChange={(_, page) => setParams(toSearchParams({ ...filters, page: page + 1 }))}
          onRowsPerPageChange={(e) => update({ pageSize: Number(e.target.value) })}
          labelRowsPerPage={t('common.rowsPerPage')}
          labelDisplayedRows={({ from, to, count }) => t('common.displayedRows', { from, to, count })}
        />
      </Paper>
    </>
  )
}
