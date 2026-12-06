import {
  Alert,
  Box,
  Collapse,
  IconButton,
  LinearProgress,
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
import { Fragment, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link as RouterLink, useSearchParams } from 'react-router'
import { api, unwrap } from '../../api/client'
import { formatDateTime } from '../../format'

const pageSize = 25

function pretty(json: string | null | undefined) {
  if (!json) return '—'
  try {
    return JSON.stringify(JSON.parse(json), null, 2)
  } catch {
    return json
  }
}

export function AuditPage() {
  const { t } = useTranslation()
  const [params, setParams] = useSearchParams()
  const ruleCode = params.get('rule') ?? ''
  const from = params.get('from') ?? ''
  const to = params.get('to') ?? ''
  const page = Number(params.get('page')) || 1
  const [open, setOpen] = useState<number | null>(null)

  const set = (key: string, value: string) => {
    const next = new URLSearchParams(params)
    if (value) next.set(key, value)
    else next.delete(key)
    if (key !== 'page') next.delete('page')
    setParams(next, { replace: true })
  }

  const query = useQuery({
    queryKey: ['rules', 'audit', ruleCode, from, to, page],
    queryFn: () =>
      unwrap(
        api.GET('/api/v1/rules/audit', {
          params: {
            query: {
              RuleCode: ruleCode || undefined,
              // Date inputs give a day; the API takes a moment in time (UTC), "to" includes the whole day.
              From: from ? new Date(`${from}T00:00:00`).toISOString() : undefined,
              To: to ? new Date(`${to}T23:59:59.999`).toISOString() : undefined,
              Page: page,
              PageSize: pageSize,
            },
          },
        }),
      ),
    placeholderData: keepPreviousData,
  })

  return (
    <>
      <Typography variant="h4" gutterBottom>
        {t('audit.title')}
      </Typography>
      <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2} sx={{ mb: 2 }}>
        <TextField label={t('audit.ruleCode')} value={ruleCode} onChange={(e) => set('rule', e.target.value.toUpperCase())} />
        <TextField type="date" label={t('audit.from')} value={from} onChange={(e) => set('from', e.target.value)} slotProps={{ inputLabel: { shrink: true } }} />
        <TextField type="date" label={t('audit.to')} value={to} onChange={(e) => set('to', e.target.value)} slotProps={{ inputLabel: { shrink: true } }} />
      </Stack>

      {query.error && <Alert severity="error">{query.error.message}</Alert>}
      <Paper>
        {query.isFetching && <LinearProgress />}
        <Table size="small">
          <TableHead>
            <TableRow>
              <TableCell />
              <TableCell>{t('audit.when')}</TableCell>
              <TableCell>{t('audit.rule')}</TableCell>
              <TableCell>{t('audit.action')}</TableCell>
              <TableCell>{t('audit.who')}</TableCell>
            </TableRow>
          </TableHead>
          <TableBody>
            {(query.data?.items ?? []).map((a) => (
              <Fragment key={a.id}>
                <TableRow hover>
                  <TableCell padding="checkbox">
                    <IconButton
                      size="small"
                      aria-label={t('audit.showChanges')}
                      onClick={() => setOpen(open === a.id ? null : (a.id ?? null))}
                    >
                      {open === a.id ? '▾' : '▸'}
                    </IconButton>
                  </TableCell>
                  <TableCell>{formatDateTime(a.changedAt)}</TableCell>
                  <TableCell>
                    <RouterLink to={`/rules/${a.ruleId}`}>{a.ruleCode}</RouterLink>
                  </TableCell>
                  <TableCell>{a.action}</TableCell>
                  <TableCell>{a.changedByEmail ?? a.changedBy}</TableCell>
                </TableRow>
                <TableRow>
                  <TableCell colSpan={5} sx={{ py: 0, borderBottom: open === a.id ? undefined : 'none' }}>
                    <Collapse in={open === a.id} unmountOnExit>
                      <Box sx={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 2, py: 1 }}>
                        {[
                          [t('audit.before'), a.oldValueJson],
                          [t('audit.after'), a.newValueJson],
                        ].map(([title, json]) => (
                          <Box key={title}>
                            <Typography variant="subtitle2">{title}</Typography>
                            <Box component="pre" sx={{ m: 0, fontSize: 12, whiteSpace: 'pre-wrap', bgcolor: 'action.hover', p: 1 }}>
                              {pretty(json)}
                            </Box>
                          </Box>
                        ))}
                      </Box>
                    </Collapse>
                  </TableCell>
                </TableRow>
              </Fragment>
            ))}
            {query.data?.items?.length === 0 && (
              <TableRow>
                <TableCell colSpan={5}>{t('audit.none')}</TableCell>
              </TableRow>
            )}
          </TableBody>
        </Table>
        <TablePagination
          component="div"
          count={query.data?.totalCount ?? 0}
          page={page - 1}
          rowsPerPage={pageSize}
          rowsPerPageOptions={[pageSize]}
          onPageChange={(_, p) => set('page', String(p + 1))}
          labelDisplayedRows={({ from: f, to: l, count }) => t('common.displayedRows', { from: f, to: l, count })}
        />
      </Paper>
    </>
  )
}
