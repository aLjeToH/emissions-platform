import {
  Alert,
  Box,
  CircularProgress,
  MenuItem,
  Paper,
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableRow,
  TextField,
  Typography,
  useTheme,
} from '@mui/material'
import { useQuery } from '@tanstack/react-query'
import { useMemo, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { useParams } from 'react-router'
import { CartesianGrid, Line, LineChart, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts'
import { api, isNotFound, unwrap, type Schemas } from '../../api/client'
import { useAuth } from '../../auth/AuthContext'
import { PriorityChip } from '../../components/PriorityChip'
import { formatPercent, formatTonnes } from '../../format'
import { useNames } from '../../i18n/names'

type Facility = Schemas['FacilityDetailsDto']

export function FacilityPage() {
  const { t } = useTranslation()
  const id = Number(useParams().id)
  const { hasRole } = useAuth()

  const facility = useQuery({
    queryKey: ['facility', id],
    queryFn: () => unwrap(api.GET('/api/v1/facilities/{id}', { params: { path: { id } } })),
    enabled: Number.isInteger(id),
  })

  if (facility.isLoading) return <CircularProgress />
  if (facility.error || !facility.data) {
    return <Alert severity="warning">{facility.error && !isNotFound(facility.error) ? facility.error.message : t('facilities.notFound')}</Alert>
  }

  return (
    <>
      <Typography variant="h4">{facility.data.name || t('common.noName')}</Typography>
      <Typography color="text.secondary" gutterBottom>
        {facility.data.parentCompanyName}
      </Typography>
      <Box sx={{ display: 'grid', gap: 3, gridTemplateColumns: { xs: '1fr', lg: '1fr 2fr' }, mt: 2 }}>
        <FacilityInfo facility={facility.data} />
        <EmissionsChart facilityId={id} />
      </Box>
      {hasRole('Analyst', 'Admin') && <FacilityAssessments facilityId={id} />}
    </>
  )
}

function FacilityInfo({ facility: f }: { facility: Facility }) {
  const { t } = useTranslation()
  const names = useNames()
  const rows: [string, string | null | undefined][] = [
    ['ID', String(f.id)],
    ['INSPIRE ID', f.inspireId],
    [t('common.country'), names.country(f.countryCode, f.countryName)],
    [t('facilities.address'), [f.streetName, f.city].filter(Boolean).join(', ')],
    [t('facilities.coordinates'), f.latitude != null ? `${f.latitude}, ${f.longitude}` : null],
    [t('common.sector'), f.sectorCode && `${f.sectorCode}. ${names.sector(f.sectorCode, f.sectorName)}`],
    [t('facilities.activity'), f.activityCode && `${f.activityCode}. ${f.activityName}`],
    ['NACE', f.naceCode && `${f.naceCode}. ${f.naceName}`],
    [t('facilities.cluster'), f.cluster?.code && `${f.cluster.code}. ${f.cluster.name}`],
  ]
  return (
    <Paper sx={{ p: 2 }}>
      <Typography variant="h6" gutterBottom>
        {t('facilities.info')}
      </Typography>
      <Table size="small">
        <TableBody>
          {rows.map(([label, value]) => (
            <TableRow key={label}>
              <TableCell component="th" sx={{ fontWeight: 500, width: 150 }}>
                {label}
              </TableCell>
              <TableCell>{value || '—'}</TableCell>
            </TableRow>
          ))}
        </TableBody>
      </Table>
    </Paper>
  )
}

function EmissionsChart({ facilityId }: { facilityId: number }) {
  const { t } = useTranslation()
  const color = useTheme().palette.primary.main
  const emissions = useQuery({
    queryKey: ['facility', facilityId, 'emissions'],
    queryFn: () => unwrap(api.GET('/api/v1/facilities/{id}/emissions', { params: { path: { id: facilityId } } })),
  })

  // Pollutants ordered by their largest release, so the default choice is the main one.
  const pollutants = useMemo(() => {
    const max = new Map<string, { name: string; kg: number }>()
    for (const e of emissions.data ?? []) {
      const code = e.pollutantCode ?? ''
      const current = max.get(code)
      if (!current || (e.releaseKg ?? 0) > current.kg) max.set(code, { name: e.pollutantName ?? code, kg: e.releaseKg ?? 0 })
    }
    return [...max.entries()].sort((a, b) => b[1].kg - a[1].kg).map(([code, v]) => ({ code, name: v.name }))
  }, [emissions.data])

  const [chosen, setChosen] = useState<string | null>(null)
  const pollutant = chosen ?? pollutants[0]?.code ?? ''
  const series = (emissions.data ?? []).filter((e) => e.pollutantCode === pollutant).sort((a, b) => (a.year ?? 0) - (b.year ?? 0))

  return (
    <Paper sx={{ p: 2 }}>
      <Box sx={{ display: 'flex', alignItems: 'center', gap: 2, flexWrap: 'wrap' }}>
        <Typography variant="h6" sx={{ flexGrow: 1 }}>
          {t('facilities.emissionsByYear')}
        </Typography>
        {pollutants.length > 0 && (
          <TextField
            select
            size="small"
            label={t('common.pollutant')}
            value={pollutant}
            onChange={(e) => setChosen(e.target.value)}
            sx={{ minWidth: 260 }}
          >
            {pollutants.map((p) => (
              <MenuItem key={p.code} value={p.code}>
                {p.name}
              </MenuItem>
            ))}
          </TextField>
        )}
      </Box>
      <Box sx={{ height: 320, mt: 2 }}>
        {emissions.isLoading ? (
          <CircularProgress />
        ) : series.length === 0 ? (
          <Alert severity="info">{t('facilities.noEmissions')}</Alert>
        ) : (
          <ResponsiveContainer>
            <LineChart data={series} margin={{ top: 8, right: 24 }}>
              <CartesianGrid vertical={false} strokeDasharray="3 3" />
              <XAxis dataKey="year" tick={{ fontSize: 12 }} />
              <YAxis tickFormatter={formatTonnes} width={90} tick={{ fontSize: 12 }} />
              <Tooltip
                formatter={(value, _, item) => {
                  const row = item.payload as (typeof series)[number]
                  const accidental = row.accidentalReleaseKg ? t('facilities.accidental', { value: formatTonnes(row.accidentalReleaseKg) }) : ''
                  return [`${formatTonnes(Number(value))}${accidental}`, t('common.releases')]
                }}
              />
              <Line dataKey="releaseKg" stroke={color} strokeWidth={2} dot={{ r: 4 }} activeDot={{ r: 6 }} />
            </LineChart>
          </ResponsiveContainer>
        )}
      </Box>
    </Paper>
  )
}

function FacilityAssessments({ facilityId }: { facilityId: number }) {
  const { t } = useTranslation()
  const assessments = useQuery({
    queryKey: ['assessments', 'facility', facilityId],
    queryFn: () =>
      unwrap(api.GET('/api/v1/assessments', { params: { query: { FacilityId: facilityId, PageSize: 100 } } })),
  })
  const items = [...(assessments.data?.items ?? [])].sort(
    (a, b) => (b.year ?? 0) - (a.year ?? 0) || (b.priority?.rank ?? 0) - (a.priority?.rank ?? 0),
  )

  return (
    <Paper sx={{ p: 2, mt: 3 }}>
      <Typography variant="h6" gutterBottom>
        {t('facilities.conclusions')}
      </Typography>
      {assessments.isLoading && <CircularProgress />}
      {assessments.error && <Alert severity="error">{assessments.error.message}</Alert>}
      {!assessments.isLoading && items.length === 0 && <Alert severity="info">{t('facilities.noConclusions')}</Alert>}
      {items.length > 0 && (
        <Table size="small">
          <TableHead>
            <TableRow>
              <TableCell>{t('common.year')}</TableCell>
              <TableCell>{t('common.pollutant')}</TableCell>
              <TableCell align="right">{t('common.releases')}</TableCell>
              <TableCell align="right">{t('common.trendIndex')}</TableCell>
              <TableCell align="right">{t('common.countryShare')}</TableCell>
              <TableCell>{t('common.priority')}</TableCell>
              <TableCell>{t('common.forecast')}</TableCell>
            </TableRow>
          </TableHead>
          <TableBody>
            {items.map((a) => (
              <TableRow key={`${a.year}-${a.pollutantCode}`} hover>
                <TableCell>{a.year}</TableCell>
                <TableCell>{a.pollutantCode}</TableCell>
                <TableCell align="right">{a.releaseKg != null ? formatTonnes(a.releaseKg) : '—'}</TableCell>
                <TableCell align="right">{a.trendIndex?.toFixed(2) ?? '—'}</TableCell>
                <TableCell align="right">
                  {a.contributionSharePercent != null ? formatPercent(a.contributionSharePercent) : '—'}
                </TableCell>
                <TableCell>
                  <PriorityChip priority={a.priority} />
                </TableCell>
                <TableCell>{a.forecastClass ?? '—'}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      )}
    </Paper>
  )
}
