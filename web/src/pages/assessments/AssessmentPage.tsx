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
import { Link as RouterLink, useParams } from 'react-router'
import { api, unwrap } from '../../api/client'
import { PriorityChip } from '../../components/PriorityChip'
import { formatPercent, formatTonnes } from '../../format'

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
  if (query.error || !query.data) return <Alert severity="warning">{query.error?.message ?? 'Висновок не знайдено.'}</Alert>
  const a = query.data

  return (
    <>
      <Typography variant="h4">
        {a.pollutantCode}, {a.year}
      </Typography>
      <Typography gutterBottom>
        <RouterLink to={`/facilities/${a.facilityId}`}>{a.facilityName}</RouterLink> ({a.countryName}, сектор {a.sectorCode},
        діяльність {a.activityCode})
      </Typography>

      <Paper sx={{ p: 2, my: 2 }}>
        <Box sx={{ display: 'flex', gap: 2, alignItems: 'center', flexWrap: 'wrap', mb: 1 }}>
          <PriorityChip priority={a.priority} />
          <Typography variant="body2" color="text.secondary">
            базовий пріоритет {a.basePriorityRank}, зсув {(a.priorityShift ?? 0) >= 0 ? '+' : ''}
            {a.priorityShift}; прогноз на {a.forecastYear}: {a.forecastClass ?? '—'}
            {a.forecastProbability != null && ` (${formatPercent(a.forecastProbability * 100)})`}
          </Typography>
        </Box>
        {a.dataCheckRequired && (
          <Alert severity="warning" sx={{ mb: 1 }}>
            Потрібна перевірка даних.
          </Alert>
        )}
        <Typography variant="subtitle1" sx={{ fontWeight: 500 }}>
          Рекомендація
        </Typography>
        <Typography sx={{ mb: 2 }}>{a.recommendationUa}</Typography>
        <Typography variant="subtitle1" sx={{ fontWeight: 500 }}>
          Пояснення
        </Typography>
        <Typography sx={{ whiteSpace: 'pre-line' }}>{a.explanationUa}</Typography>
      </Paper>

      <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', md: '1fr 1fr 1fr' } }}>
        <Facts
          title="Показники"
          rows={[
            ['Викиди', kg(a.kpi?.releaseKg)],
            ['з них аварійні', kg(a.kpi?.accidentalReleaseKg)],
            ['Базовий рівень (3 роки)', kg(a.kpi?.baseline3YearKg)],
            ['Індекс тренду', a.kpi?.trendIndex?.toFixed(2)],
            ['Частка аварійних', pct(a.kpi?.accidentalSharePercent)],
            ['Частка в країні', pct(a.kpi?.contributionSharePercent)],
            ['Підприємств сектору в країні', a.kpi?.sectorFacilitiesInCountry?.toString()],
          ]}
        />
        <Facts
          title="Рівні"
          rows={[
            ['Тренд', a.levels?.trend],
            ['Внесок', a.levels?.contribution],
            ['Аварійність', a.levels?.accident],
            ['Діапазон тренду', a.levels?.trendRange],
          ]}
        />
        <Facts
          title="Ознаки"
          rows={[
            ['Клас розміру', a.features?.sizeClass],
            ['Метод визначення', a.features?.methodType],
            ['Історія', a.features?.historyBand],
            ['Група сектору', a.features?.sectorGroupBand],
            ['Кластер', a.features?.clusterCode],
          ]}
        />
      </Box>

      <Paper sx={{ p: 2, mt: 2 }}>
        <Typography variant="h6">Правила, що спрацювали</Typography>
        <Typography variant="body2" color="text.secondary" gutterBottom>
          Виділені правила вибрані під час розв'язання конфлікту; решта спрацювали, але не вплинули на висновок.
        </Typography>
        <Table size="small">
          <TableHead>
            <TableRow>
              <TableCell>Код</TableCell>
              <TableCell>Тип</TableCell>
              <TableCell>Джерело</TableCell>
              <TableCell>Опис</TableCell>
              <TableCell align="right">Довіра</TableCell>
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
