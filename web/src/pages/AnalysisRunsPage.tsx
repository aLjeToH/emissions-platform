import {
  Alert,
  Button,
  Chip,
  MenuItem,
  Paper,
  Stack,
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableRow,
  TextField,
  Typography,
} from '@mui/material'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api, problemTitle, unwrap, type Schemas } from '../api/client'
import { useYears } from '../api/reference'
import { formatDateTime } from '../format'

type Run = Schemas['AnalysisRunDto']

const statusColor: Record<string, 'default' | 'info' | 'success' | 'error'> = {
  Queued: 'default',
  Running: 'info',
  Completed: 'success',
  Failed: 'error',
}

const isActive = (run: Run) => run.status === 'Queued' || run.status === 'Running'

export function AnalysisRunsPage() {
  const { t } = useTranslation()
  const queryClient = useQueryClient()
  const years = useYears().data ?? []
  const [year, setYear] = useState<number | ''>('')
  const selectedYear = year === '' ? years.at(-1) : year

  // While a run is queued or running, ask the API every 2.5 s; otherwise do not poll.
  const runs = useQuery({
    queryKey: ['analysis-runs'],
    queryFn: () => unwrap(api.GET('/api/v1/analysis-runs', { params: { query: { PageSize: 20 } } })),
    refetchInterval: (query) => ((query.state.data?.items ?? []).some(isActive) ? 2500 : false),
    staleTime: 0,
  })

  // When a run finishes, cached conclusions and statistics of that year are out of date.
  const activeIds = useRef(new Set<number>())
  useEffect(() => {
    const items = runs.data?.items ?? []
    const finished = items.filter((r) => activeIds.current.has(r.id ?? 0) && !isActive(r))
    if (finished.length > 0) {
      void queryClient.invalidateQueries({ queryKey: ['assessments'] })
      void queryClient.invalidateQueries({ queryKey: ['stats'] })
    }
    activeIds.current = new Set(items.filter(isActive).map((r) => r.id ?? 0))
  }, [runs.data, queryClient])

  const start = useMutation({
    mutationFn: async (runYear: number) => {
      const { data, error, response } = await api.POST('/api/v1/analysis-runs', { body: { year: runYear } })
      if (!data) {
        if (response.status === 409) throw new Error(t('runs.alreadyRunning', { year: runYear }))
        throw new Error(problemTitle(error, t('runs.startFailed')))
      }
      return data
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['analysis-runs'] }),
  })

  return (
    <>
      <Typography variant="h4" gutterBottom>
        {t('runs.title')}
      </Typography>

      <Paper sx={{ p: 2, mb: 2 }}>
        <Typography variant="body2" color="text.secondary" gutterBottom>
          {t('runs.hint')}
        </Typography>
        <Stack direction="row" spacing={2} sx={{ alignItems: 'center' }}>
          <TextField
            select
            size="small"
            label={t('common.year')}
            value={selectedYear ?? ''}
            onChange={(e) => setYear(Number(e.target.value))}
            sx={{ minWidth: 120 }}
          >
            {years.map((y) => (
              <MenuItem key={y} value={y}>
                {y}
              </MenuItem>
            ))}
          </TextField>
          <Button
            variant="contained"
            disabled={selectedYear === undefined || start.isPending}
            onClick={() => selectedYear !== undefined && start.mutate(selectedYear)}
          >
            {t('runs.start')}
          </Button>
        </Stack>
        {start.error && (
          <Alert severity="warning" sx={{ mt: 2 }}>
            {start.error.message}
          </Alert>
        )}
        {start.isSuccess && (
          <Alert severity="success" sx={{ mt: 2 }}>
            {t('runs.queued', { id: start.data.id })}
          </Alert>
        )}
      </Paper>

      {runs.error && <Alert severity="error">{runs.error.message}</Alert>}
      <Paper>
        <Table size="small">
          <TableHead>
            <TableRow>
              <TableCell>{t('runs.number')}</TableCell>
              <TableCell>{t('common.year')}</TableCell>
              <TableCell>{t('runs.status')}</TableCell>
              <TableCell>{t('runs.requestedBy')}</TableCell>
              <TableCell>{t('runs.created')}</TableCell>
              <TableCell align="right">{t('runs.duration')}</TableCell>
              <TableCell align="right">{t('runs.conclusions')}</TableCell>
              <TableCell>{t('runs.error')}</TableCell>
            </TableRow>
          </TableHead>
          <TableBody>
            {(runs.data?.items ?? []).map((r) => {
              const status = r.status ?? ''
              return (
                <TableRow key={r.id}>
                  <TableCell>{r.id}</TableCell>
                  <TableCell>{r.year}</TableCell>
                  <TableCell>
                    <Chip size="small" label={t(`runs.statuses.${status}`, { defaultValue: status })} color={statusColor[status] ?? 'default'} />
                  </TableCell>
                  <TableCell title={r.requestedBy ?? undefined}>{r.requestedByEmail ?? r.requestedBy}</TableCell>
                  <TableCell>{formatDateTime(r.createdAt)}</TableCell>
                  <TableCell align="right">{r.durationSeconds != null ? t('runs.seconds', { value: r.durationSeconds.toFixed(1) }) : '—'}</TableCell>
                  <TableCell align="right">{r.processedCount ?? '—'}</TableCell>
                  <TableCell>{r.error}</TableCell>
                </TableRow>
              )
            })}
            {runs.data?.items?.length === 0 && (
              <TableRow>
                <TableCell colSpan={8}>{t('runs.none')}</TableCell>
              </TableRow>
            )}
          </TableBody>
        </Table>
      </Paper>
    </>
  )
}
