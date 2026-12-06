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
import { api, problemTitle, unwrap, type Schemas } from '../api/client'
import { useYears } from '../api/reference'

type Run = Schemas['AnalysisRunDto']

const statusView: Record<string, { label: string; color: 'default' | 'info' | 'success' | 'error' }> = {
  Queued: { label: 'У черзі', color: 'default' },
  Running: { label: 'Виконується', color: 'info' },
  Completed: { label: 'Завершено', color: 'success' },
  Failed: { label: 'Помилка', color: 'error' },
}

const isActive = (run: Run) => run.status === 'Queued' || run.status === 'Running'
const dateTime = new Intl.DateTimeFormat('uk-UA', { dateStyle: 'short', timeStyle: 'medium' })

export function AnalysisRunsPage() {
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
        if (response.status === 409) throw new Error(`Аналіз за ${runYear} рік уже в черзі або виконується.`)
        throw new Error(problemTitle(error, 'Не вдалося запустити аналіз.'))
      }
      return data
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['analysis-runs'] }),
  })

  return (
    <>
      <Typography variant="h4" gutterBottom>
        Запуски аналізу
      </Typography>

      <Paper sx={{ p: 2, mb: 2 }}>
        <Typography variant="body2" color="text.secondary" gutterBottom>
          Запуск перераховує висновки експертної системи за один рік (процедура es.usp_RunInference). Одночасно
          виконується один запуск, інші чекають у черзі.
        </Typography>
        <Stack direction="row" spacing={2} sx={{ alignItems: 'center' }}>
          <TextField
            select
            size="small"
            label="Рік"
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
            Запустити
          </Button>
        </Stack>
        {start.error && (
          <Alert severity="warning" sx={{ mt: 2 }}>
            {start.error.message}
          </Alert>
        )}
        {start.isSuccess && (
          <Alert severity="success" sx={{ mt: 2 }}>
            Запуск №{start.data.id} поставлено в чергу.
          </Alert>
        )}
      </Paper>

      {runs.error && <Alert severity="error">{runs.error.message}</Alert>}
      <Paper>
        <Table size="small">
          <TableHead>
            <TableRow>
              <TableCell>№</TableCell>
              <TableCell>Рік</TableCell>
              <TableCell>Статус</TableCell>
              <TableCell>Хто запустив</TableCell>
              <TableCell>Створено</TableCell>
              <TableCell align="right">Тривалість</TableCell>
              <TableCell align="right">Висновків</TableCell>
              <TableCell>Помилка</TableCell>
            </TableRow>
          </TableHead>
          <TableBody>
            {(runs.data?.items ?? []).map((r) => {
              const view = statusView[r.status ?? ''] ?? { label: r.status ?? '', color: 'default' as const }
              return (
                <TableRow key={r.id}>
                  <TableCell>{r.id}</TableCell>
                  <TableCell>{r.year}</TableCell>
                  <TableCell>
                    <Chip size="small" label={view.label} color={view.color} />
                  </TableCell>
                  <TableCell>{r.requestedBy}</TableCell>
                  <TableCell>{r.createdAt && dateTime.format(new Date(r.createdAt))}</TableCell>
                  <TableCell align="right">{r.durationSeconds != null ? `${r.durationSeconds.toFixed(1)} с` : '—'}</TableCell>
                  <TableCell align="right">{r.processedCount ?? '—'}</TableCell>
                  <TableCell>{r.error}</TableCell>
                </TableRow>
              )
            })}
            {runs.data?.items?.length === 0 && (
              <TableRow>
                <TableCell colSpan={8}>Запусків ще не було.</TableCell>
              </TableRow>
            )}
          </TableBody>
        </Table>
      </Paper>
    </>
  )
}
