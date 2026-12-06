import {
  Alert,
  Chip,
  LinearProgress,
  MenuItem,
  Paper,
  Stack,
  Table,
  TableBody,
  TableCell,
  TableHead,
  TablePagination,
  TableRow,
  TextField,
  Typography,
} from '@mui/material'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useNavigate, useSearchParams } from 'react-router'
import { api, unwrap } from '../../api/client'

const knowledgeSources = ['NORMATIVE', 'EXPERT', 'DATA_MINING'] as const
const pageSize = 25

export function RulesPage() {
  const [params, setParams] = useSearchParams()
  const navigate = useNavigate()
  const source = params.get('source') ?? ''
  const type = params.get('type') ?? ''
  const active = params.get('active') ?? ''
  const page = Number(params.get('page')) || 1

  const set = (key: string, value: string) => {
    const next = new URLSearchParams(params)
    if (value) next.set(key, value)
    else next.delete(key)
    if (key !== 'page') next.delete('page')
    setParams(next, { replace: true })
  }

  const query = useQuery({
    queryKey: ['rules', source, type, active, page],
    queryFn: () =>
      unwrap(
        api.GET('/api/v1/rules', {
          params: {
            query: {
              Source: source || undefined,
              Type: type || undefined,
              IsActive: active === '' ? undefined : active === 'true',
              Page: page,
              PageSize: pageSize,
            },
          },
        }),
      ),
    placeholderData: keepPreviousData,
  })

  const select = (label: string, value: string, key: string, options: [string, string][]) => (
    <TextField
      select
      label={label}
      value={value}
      onChange={(e) => set(key, e.target.value)}
      slotProps={{ inputLabel: { shrink: true }, select: { displayEmpty: true } }}
      sx={{ minWidth: 180 }}
    >
      <MenuItem value="">Усі</MenuItem>
      {options.map(([v, text]) => (
        <MenuItem key={v} value={v}>
          {text}
        </MenuItem>
      ))}
    </TextField>
  )

  return (
    <>
      <Typography variant="h4" gutterBottom>
        База знань
      </Typography>
      <Typography color="text.secondary" sx={{ mb: 2 }}>
        Експертні правила (EXPERT) можна редагувати повністю; нормативні та отримані з Data Mining — лише вмикати й
        вимикати. Зміни діють з наступного запуску аналізу.
      </Typography>

      <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2} sx={{ mb: 2 }}>
        {select('Джерело', source, 'source', knowledgeSources.map((s) => [s, s]))}
        {select('Тип', type, 'type', [
          ['BASE', 'BASE'],
          ['MODIFIER', 'MODIFIER'],
        ])}
        {select('Стан', active, 'active', [
          ['true', 'Увімкнені'],
          ['false', 'Вимкнені'],
        ])}
      </Stack>

      {query.error && <Alert severity="error">{query.error.message}</Alert>}
      <Paper>
        {query.isFetching && <LinearProgress />}
        <Table size="small">
          <TableHead>
            <TableRow>
              <TableCell>Код</TableCell>
              <TableCell>Тип</TableCell>
              <TableCell>Джерело</TableCell>
              <TableCell>Опис</TableCell>
              <TableCell align="right">Пріоритет / зсув</TableCell>
              <TableCell align="right">Умов</TableCell>
              <TableCell>Стан</TableCell>
            </TableRow>
          </TableHead>
          <TableBody>
            {(query.data?.items ?? []).map((r) => (
              <TableRow key={r.id} hover sx={{ cursor: 'pointer' }} onClick={() => void navigate(`/rules/${r.id}`)}>
                <TableCell sx={{ fontWeight: 500 }}>{r.code}</TableCell>
                <TableCell>{r.type}</TableCell>
                <TableCell>{r.knowledgeSource}</TableCell>
                <TableCell>{r.descriptionUa}</TableCell>
                <TableCell align="right">{r.type === 'BASE' ? r.priorityRank : `${(r.priorityShift ?? 0) > 0 ? '+' : ''}${r.priorityShift}`}</TableCell>
                <TableCell align="right">{r.conditionCount}</TableCell>
                <TableCell>
                  <Chip size="small" label={r.isActive ? 'Увімкнене' : 'Вимкнене'} color={r.isActive ? 'success' : 'default'} />
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
        <TablePagination
          component="div"
          count={query.data?.totalCount ?? 0}
          page={page - 1}
          rowsPerPage={pageSize}
          rowsPerPageOptions={[pageSize]}
          onPageChange={(_, p) => set('page', String(p + 1))}
          labelDisplayedRows={({ from, to, count }) => `${from}–${to} з ${count}`}
        />
      </Paper>
    </>
  )
}
