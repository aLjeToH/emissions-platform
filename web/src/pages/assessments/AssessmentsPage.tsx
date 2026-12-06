import {
  Alert,
  Autocomplete,
  Box,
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
  TextField,
  Typography,
} from '@mui/material'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { Link as RouterLink, useSearchParams } from 'react-router'
import { api, unwrap } from '../../api/client'
import { useCountries, usePollutants, useSectors, useYears } from '../../api/reference'
import { PriorityChip } from '../../components/PriorityChip'
import { formatPercent, formatTonnes } from '../../format'
import { useNames } from '../../i18n/names'

const pageSizes = [20, 50, 100]

/** Filters in the URL: /assessments?year=2022&priority=4&country=PL&page=2 */
function useAssessmentFilters() {
  const [params, setParams] = useSearchParams()
  const years = useYears().data ?? []
  const num = (key: string) => (params.get(key) === null ? undefined : Number(params.get(key)))

  const values = {
    year: num('year') ?? years.at(-1),
    priority: num('priority'),
    country: params.get('country') ?? '',
    sector: params.get('sector') ?? '',
    pollutant: params.get('pollutant') ?? '',
    page: num('page') ?? 1,
    pageSize: pageSizes.includes(num('pageSize') ?? 0) ? num('pageSize')! : pageSizes[0],
  }

  /** Sets the given values; any filter change (not paging) goes back to page 1. */
  const update = (changes: Partial<typeof values>) => {
    const next = { ...values, page: 1, ...changes }
    const result = new URLSearchParams()
    for (const [key, value] of Object.entries(next)) {
      if (value !== undefined && value !== '' && !(key === 'page' && value === 1)) result.set(key, String(value))
    }
    setParams(result, { replace: true })
  }

  return { values, update, years }
}

export function AssessmentsPage() {
  const { t } = useTranslation()
  const names = useNames()
  const { values: f, update, years } = useAssessmentFilters()
  const countries = useCountries().data ?? []
  const sectors = useSectors().data ?? []
  const pollutants = usePollutants().data ?? []

  const summary = useQuery({
    queryKey: ['assessments', 'summary', f.year, f.country],
    queryFn: () =>
      unwrap(api.GET('/api/v1/assessments/summary', { params: { query: { Year: f.year, Country: f.country || undefined } } })),
    enabled: f.year !== undefined,
  })

  const list = useQuery({
    queryKey: ['assessments', 'list', f],
    queryFn: () =>
      unwrap(
        api.GET('/api/v1/assessments', {
          params: {
            query: {
              Year: f.year,
              Priority: f.priority,
              Country: f.country || undefined,
              Sector: f.sector || undefined,
              Pollutant: f.pollutant || undefined,
              Page: f.page,
              PageSize: f.pageSize,
            },
          },
        }),
      ),
    enabled: f.year !== undefined,
    placeholderData: keepPreviousData,
  })

  const rows = list.data?.items ?? []

  return (
    <>
      <Typography variant="h4" gutterBottom>
        {t('assessments.title')}
      </Typography>

      <Stack direction={{ xs: 'column', md: 'row' }} spacing={2} sx={{ mb: 2 }}>
        <TextField select label={t('common.year')} value={f.year ?? ''} onChange={(e) => update({ year: Number(e.target.value) })} sx={{ minWidth: 110 }}>
          {years.map((y) => (
            <MenuItem key={y} value={y}>
              {y}
            </MenuItem>
          ))}
        </TextField>
        <TextField
          select
          label={t('common.country')}
          value={f.country}
          onChange={(e) => update({ country: e.target.value })}
          slotProps={{ inputLabel: { shrink: true }, select: { displayEmpty: true } }}
          sx={{ minWidth: 170 }}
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
          value={f.sector}
          onChange={(e) => update({ sector: e.target.value })}
          slotProps={{ inputLabel: { shrink: true }, select: { displayEmpty: true } }}
          sx={{ minWidth: 200 }}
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
          value={pollutants.find((p) => p.code === f.pollutant) ?? null}
          onChange={(_, option) => update({ pollutant: option?.code ?? '' })}
          getOptionLabel={(option) => option.name ?? option.code ?? ''}
          isOptionEqualToValue={(a, b) => a.code === b.code}
          renderInput={(p) => <TextField {...p} label={t('common.pollutant')} />}
          sx={{ minWidth: 260 }}
        />
      </Stack>

      {/* Summary by priority; a click filters the table by that priority. */}
      <Paper sx={{ p: 2, mb: 2 }}>
        <Typography variant="body2" color="text.secondary" gutterBottom>
          {t('assessments.total', { year: f.year, count: summary.data?.totalCount ?? '…' })}
        </Typography>
        <Box sx={{ display: 'flex', gap: 1, flexWrap: 'wrap', alignItems: 'center' }}>
          {(summary.data?.byPriority ?? []).map((p) => (
            <Box
              key={p.priority?.rank}
              sx={{ opacity: f.priority === undefined || f.priority === p.priority?.rank ? 1 : 0.4 }}
            >
              <PriorityChip
                priority={p.priority}
                onClick={() => update({ priority: f.priority === p.priority?.rank ? undefined : p.priority?.rank })}
              />{' '}
              <Typography component="span" variant="body2">
                {p.count}
              </Typography>
            </Box>
          ))}
        </Box>
      </Paper>

      {(list.error || summary.error) && <Alert severity="error">{(list.error ?? summary.error)?.message}</Alert>}

      <Paper>
        {list.isFetching && <LinearProgress />}
        <TableContainer>
          <Table size="small">
            <TableHead>
              <TableRow>
                <TableCell>{t('assessments.facility')}</TableCell>
                <TableCell>{t('common.country')}</TableCell>
                <TableCell>{t('common.pollutant')}</TableCell>
                <TableCell align="right">{t('common.releases')}</TableCell>
                <TableCell align="right">{t('common.trendIndex')}</TableCell>
                <TableCell align="right">{t('common.countryShare')}</TableCell>
                <TableCell>{t('common.priority')}</TableCell>
                <TableCell />
              </TableRow>
            </TableHead>
            <TableBody>
              {rows.map((a) => (
                <TableRow key={`${a.facilityId}-${a.pollutantCode}`} hover>
                  <TableCell>
                    <RouterLink to={`/facilities/${a.facilityId}`}>{a.facilityName || `#${a.facilityId}`}</RouterLink>
                  </TableCell>
                  <TableCell>{names.country(a.countryCode, a.countryName)}</TableCell>
                  <TableCell>{a.pollutantCode}</TableCell>
                  <TableCell align="right">{a.releaseKg != null ? formatTonnes(a.releaseKg) : '—'}</TableCell>
                  <TableCell align="right">{a.trendIndex?.toFixed(2) ?? '—'}</TableCell>
                  <TableCell align="right">
                    {a.contributionSharePercent != null ? formatPercent(a.contributionSharePercent) : '—'}
                  </TableCell>
                  <TableCell>
                    <PriorityChip priority={a.priority} />
                  </TableCell>
                  <TableCell>
                    <RouterLink to={`/assessments/${a.facilityId}/${a.pollutantCode}/${a.year}`}>{t('common.explain')}</RouterLink>
                  </TableCell>
                </TableRow>
              ))}
              {!list.isLoading && rows.length === 0 && (
                <TableRow>
                  <TableCell colSpan={8}>{t('assessments.empty')}</TableCell>
                </TableRow>
              )}
            </TableBody>
          </Table>
        </TableContainer>
        <TablePagination
          component="div"
          count={list.data?.totalCount ?? 0}
          page={f.page - 1}
          rowsPerPage={f.pageSize}
          rowsPerPageOptions={pageSizes}
          onPageChange={(_, page) => update({ ...f, page: page + 1 })}
          onRowsPerPageChange={(e) => update({ pageSize: Number(e.target.value) })}
          labelRowsPerPage={t('common.rowsPerPage')}
          labelDisplayedRows={({ from, to, count }) => t('common.displayedRows', { from, to, count })}
        />
      </Paper>
    </>
  )
}
