import {
  Alert,
  Box,
  CircularProgress,
  Paper,
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableRow,
  Typography,
} from '@mui/material'
import { useQuery } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { Link as RouterLink, useParams } from 'react-router'
import { api, isNotFound, unwrap } from '../../api/client'
import { PriorityChip } from '../../components/PriorityChip'
import { formatPercent, formatTonnes } from '../../format'
import { useNames } from '../../i18n/names'

/** Key-value table used for KPIs, levels and features. */
function Facts({ title, rows }: { title: string; rows: [string, string | null | undefined][] }) {
  return (
    <Paper sx={{ p: 2 }}>
      <Typography variant="h6" gutterBottom>
        {title}
      </Typography>
      <Table size="small">
        <TableBody>
          {rows.map(([label, value]) => (
            <TableRow key={label}>
              <TableCell component="th" sx={{ width: '55%' }}>
                {label}
              </TableCell>
              <TableCell>{value ?? '—'}</TableCell>
            </TableRow>
          ))}
        </TableBody>
      </Table>
    </Paper>
  )
}

const kg = (value: number | null | undefined) => (value != null ? formatTonnes(value) : null)
const pct = (value: number | null | undefined) => (value != null ? formatPercent(value) : null)

export function AssessmentPage() {
  const { t, i18n } = useTranslation()
  const names = useNames()
  const { facilityId, pollutant, year } = useParams()
  const query = useQuery({
    queryKey: ['assessments', 'details', facilityId, pollutant, year],
    queryFn: () =>
      unwrap(
        api.GET('/api/v1/assessments/{facilityId}/{pollutant}/{year}', {
          params: { path: { facilityId: Number(facilityId), pollutant: pollutant ?? '', year: Number(year) } },
        }),
      ),
  })

  if (query.isLoading) return <CircularProgress />
  if (query.error || !query.data) return <Alert severity="warning">{query.error && !isNotFound(query.error) ? query.error.message : t('assessments.notFound')}</Alert>
  const a = query.data

  return (
    <>
      <Typography variant="h4">
        {a.pollutantCode}, {a.year}
      </Typography>
      <Typography gutterBottom>
        <RouterLink to={`/facilities/${a.facilityId}`}>{a.facilityName}</RouterLink> ({names.country(a.countryCode, a.countryName)},{' '}
        {t('assessments.sectorActivity', { sector: a.sectorCode, activity: a.activityCode })})
      </Typography>

      <Paper sx={{ p: 2, my: 2 }}>
        <Box sx={{ display: 'flex', gap: 2, alignItems: 'center', flexWrap: 'wrap', mb: 1 }}>
          <PriorityChip priority={a.priority} />
          <Typography variant="body2" color="text.secondary">
            {t('assessments.priorityLine', {
              base: a.basePriorityRank,
              shift: `${(a.priorityShift ?? 0) >= 0 ? '+' : ''}${a.priorityShift ?? 0}`,
              year: a.forecastYear,
              forecast: a.forecastClass ?? '—',
            })}
            {a.forecastProbability != null && ` (${formatPercent(a.forecastProbability * 100)})`}
          </Typography>
        </Box>
        {a.dataCheckRequired && (
          <Alert severity="warning" sx={{ mb: 1 }}>
            {t('assessments.dataCheck')}
          </Alert>
        )}
        <Typography variant="subtitle1" sx={{ fontWeight: 500 }}>
          {t('assessments.recommendation')}
        </Typography>
        <Typography sx={{ mb: 2 }}>{a.recommendationUa}</Typography>
        <Typography variant="subtitle1" sx={{ fontWeight: 500 }}>
          {t('common.explain')}
        </Typography>
        <Typography sx={{ whiteSpace: 'pre-line' }}>{a.explanationUa}</Typography>
        {i18n.language !== 'uk' && (
          <Typography variant="caption" color="text.secondary">
            {t('assessments.ukTextsNote')}
          </Typography>
        )}
      </Paper>

      <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', md: '1fr 1fr 1fr' } }}>
        <Facts
          title={t('assessments.kpi')}
          rows={[
            [t('common.releases'), kg(a.kpi?.releaseKg)],
            [t('assessments.accidentalPart'), kg(a.kpi?.accidentalReleaseKg)],
            [t('assessments.baseline'), kg(a.kpi?.baseline3YearKg)],
            [t('common.trendIndex'), a.kpi?.trendIndex?.toFixed(2)],
            [t('assessments.accidentalShare'), pct(a.kpi?.accidentalSharePercent)],
            [t('common.countryShare'), pct(a.kpi?.contributionSharePercent)],
            [t('assessments.sectorFacilities'), a.kpi?.sectorFacilitiesInCountry?.toString()],
          ]}
        />
        <Facts
          title={t('assessments.levels')}
          rows={[
            [t('assessments.trend'), a.levels?.trend],
            [t('assessments.contribution'), a.levels?.contribution],
            [t('assessments.accident'), a.levels?.accident],
            [t('assessments.trendRange'), a.levels?.trendRange],
          ]}
        />
        <Facts
          title={t('assessments.features')}
          rows={[
            [t('assessments.sizeClass'), a.features?.sizeClass],
            [t('assessments.method'), a.features?.methodType],
            [t('assessments.history'), a.features?.historyBand],
            [t('assessments.sectorGroup'), a.features?.sectorGroupBand],
            [t('facilities.cluster'), a.features?.clusterCode],
          ]}
        />
      </Box>

      <Paper sx={{ p: 2, mt: 2 }}>
        <Typography variant="h6">{t('assessments.firedRules')}</Typography>
        <Typography variant="body2" color="text.secondary" gutterBottom>
          {t('assessments.firedRulesHint')}
        </Typography>
        <Table size="small">
          <TableHead>
            <TableRow>
              <TableCell>{t('common.code')}</TableCell>
              <TableCell>{t('common.type')}</TableCell>
              <TableCell>{t('common.source')}</TableCell>
              <TableCell>{t('common.description')}</TableCell>
              <TableCell align="right">{t('common.confidence')}</TableCell>
            </TableRow>
          </TableHead>
          <TableBody>
            {(a.rules ?? []).map((r) => (
              <TableRow key={r.ruleCode} selected={r.isSelected}>
                <TableCell sx={{ fontWeight: r.isSelected ? 600 : undefined }}>
                  {r.ruleCode}
                  {r.isSelected && ' ✓'}
                </TableCell>
                <TableCell>{r.ruleType}</TableCell>
                <TableCell>{r.knowledgeSource}</TableCell>
                <TableCell>{r.descriptionUa}</TableCell>
                <TableCell align="right">{formatPercent((r.confidence ?? 0) * 100)}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </Paper>
    </>
  )
}
