import {
  Alert,
  Box,
  Button,
  CircularProgress,
  FormControlLabel,
  IconButton,
  MenuItem,
  Paper,
  Stack,
  Switch,
  TextField,
  Typography,
} from '@mui/material'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link as RouterLink, useParams } from 'react-router'
import { api, isNotFound, problemTitle, unwrap, validationMessages, type Schemas } from '../../api/client'
import i18n from '../../i18n'

type Rule = Schemas['RuleDetailsDto']
type Condition = Schemas['RuleConditionInput']

const operators = ['=', '<>', 'IN', '>', '>=', '<', '<=']

/** What went wrong with a save, in words for the user. */
interface SaveError {
  kind: 'conflict' | 'notEditable' | 'validation' | 'other'
  messages: string[]
}

/** Turns an API answer of PUT/PATCH into a SaveError (409 and 422 get their own text). */
function toSaveError(status: number, error: unknown): SaveError {
  if (status === 409) {
    return {
      kind: 'conflict',
      messages: [i18n.t('rules.conflict')],
    }
  }
  if (status === 422) return { kind: 'notEditable', messages: [i18n.t('rules.notEditable')] }
  const validation = validationMessages(error)
  if (validation.length > 0) return { kind: 'validation', messages: validation }
  return { kind: 'other', messages: [problemTitle(error, i18n.t('rules.saveFailed'))] }
}

class SaveFailed extends Error {
  readonly details: SaveError

  constructor(details: SaveError) {
    super(details.messages.join(' '))
    this.details = details
  }
}

export function RulePage() {
  const { t } = useTranslation()
  const id = Number(useParams().id)
  const queryClient = useQueryClient()
  const [saved, setSaved] = useState(false)
  const rule = useQuery({
    queryKey: ['rules', 'details', id],
    queryFn: () => unwrap(api.GET('/api/v1/rules/{id}', { params: { path: { id } } })),
  })

  const onSaved = (updated: Rule) => {
    setSaved(true)
    queryClient.setQueryData(['rules', 'details', id], updated)
    void queryClient.invalidateQueries({ queryKey: ['rules'], exact: false, refetchType: 'none' })
  }

  const toggle = useMutation({
    mutationFn: async (isActive: boolean) => {
      const { data, error, response } = await api.PATCH('/api/v1/rules/{id}/status', {
        params: { path: { id } },
        body: { isActive, rowVersion: rule.data?.rowVersion },
      })
      if (!data) throw new SaveFailed(toSaveError(response.status, error))
      return data
    },
    onSuccess: onSaved,
  })

  if (rule.isLoading) return <CircularProgress />
  if (rule.error || !rule.data) return <Alert severity="warning">{rule.error && !isNotFound(rule.error) ? rule.error.message : t('rules.notFound')}</Alert>
  const r = rule.data

  return (
    <>
      <Typography variant="body2">
        <RouterLink to="/rules">{t('rules.back')}</RouterLink>
      </Typography>
      <Box sx={{ display: 'flex', alignItems: 'center', gap: 2, flexWrap: 'wrap', my: 1 }}>
        <Typography variant="h4">{t('rules.rule', { code: r.code })}</Typography>
        <FormControlLabel
          control={<Switch checked={!!r.isActive} disabled={toggle.isPending} onChange={(_, on) => toggle.mutate(on)} />}
          label={r.isActive ? t('common.on') : t('common.off')}
        />
      </Box>
      <Typography color="text.secondary" gutterBottom>
        {t('rules.meta', { type: r.type, source: r.knowledgeSource, category: r.category })}
        {r.sourceReference && t('rules.metaSource', { value: r.sourceReference })}
        {r.support != null && t('rules.metaSupport', { value: r.support })}
      </Typography>
      {saved && (
        <Alert severity="success" sx={{ my: 2 }} onClose={() => setSaved(false)}>
          {t('rules.saved')}
        </Alert>
      )}
      {toggle.error instanceof SaveFailed && (
        <ConflictAwareAlert error={toggle.error.details} onReload={() => void rule.refetch().then(() => toggle.reset())} />
      )}

      {r.isEditable ? (
        // key: a new version from the server (save or reload) starts the form again from that version.
        <RuleForm key={r.rowVersion} rule={r} onSaved={onSaved} onReload={() => void rule.refetch()} />
      ) : (
        <ReadOnlyRule rule={r} />
      )}
    </>
  )
}

function ConflictAwareAlert({ error, onReload }: { error: SaveError; onReload: () => void }) {
  const { t } = useTranslation()
  return (
    <Alert
      severity={error.kind === 'conflict' ? 'warning' : 'error'}
      sx={{ my: 2 }}
      action={
        error.kind === 'conflict' ? (
          <Button color="inherit" size="small" onClick={onReload}>
            {t('rules.reload')}
          </Button>
        ) : undefined
      }
    >
      {error.messages.map((m) => (
        <div key={m}>{m}</div>
      ))}
    </Alert>
  )
}

function ReadOnlyRule({ rule: r }: { rule: Rule }) {
  const { t } = useTranslation()
  return (
    <Paper sx={{ p: 2, mt: 2 }}>
      <Alert severity="info" sx={{ mb: 2 }}>
        {t('rules.readOnly', { source: r.knowledgeSource })}
      </Alert>
      <Typography sx={{ mb: 1 }}>{r.descriptionUa}</Typography>
      <Typography variant="body2" color="text.secondary">
        {r.type === 'BASE' ? t('rules.priorityValue', { value: r.priorityRank }) : t('rules.shiftValue', { value: r.priorityShift })}; {t('rules.confidenceValue', { value: `${((r.confidence ?? 0) * 100).toFixed(1)} %` })}
        {r.forecastClass && `; ${t('rules.forecastValue', { value: r.forecastClass })}`}
      </Typography>
      <Typography variant="subtitle1" sx={{ mt: 2, fontWeight: 500 }}>
          {t('rules.conditions')}
        </Typography>
      {(r.conditions ?? []).map((c) => (
        <Typography key={c.no} sx={{ fontFamily: 'monospace' }}>
          {c.factCode} {c.operator} {c.value}
        </Typography>
      ))}
    </Paper>
  )
}

function RuleForm({ rule, onSaved, onReload }: { rule: Rule; onSaved: (r: Rule) => void; onReload: () => void }) {
  const { t } = useTranslation()
  const [form, setForm] = useState({
    descriptionUa: rule.descriptionUa ?? '',
    priorityRank: rule.priorityRank ?? 0,
    priorityShift: rule.priorityShift ?? 0,
    recommendationUa: rule.recommendationUa ?? '',
    explanationUa: rule.explanationUa ?? '',
    confidence: rule.confidence ?? 1,
  })
  const [conditions, setConditions] = useState<Condition[]>(
    (rule.conditions ?? []).map((c) => ({ factCode: c.factCode, operator: c.operator, value: c.value })),
  )
  const isBase = rule.type === 'BASE'

  const save = useMutation({
    mutationFn: async () => {
      const { data, error, response } = await api.PUT('/api/v1/rules/{id}', {
        params: { path: { id: rule.id ?? 0 } },
        body: {
          ...form,
          priorityRank: isBase ? form.priorityRank : null,
          priorityShift: isBase ? null : form.priorityShift,
          conditions,
          rowVersion: rule.rowVersion,
        },
      })
      if (!data) throw new SaveFailed(toSaveError(response.status, error))
      return data
    },
    onSuccess: onSaved,
  })

  const setCondition = (index: number, changes: Partial<Condition>) =>
    setConditions((list) => list.map((c, i) => (i === index ? { ...c, ...changes } : c)))

  return (
    <Paper
      component="form"
      sx={{ p: 2, mt: 2 }}
      onSubmit={(e) => {
        e.preventDefault()
        save.mutate()
      }}
    >
      <Stack spacing={2}>
        {save.error instanceof SaveFailed && <ConflictAwareAlert error={save.error.details} onReload={onReload} />}

        <TextField label={t('common.description')} value={form.descriptionUa} onChange={(e) => setForm({ ...form, descriptionUa: e.target.value })} />
        <Stack direction="row" spacing={2}>
          {isBase ? (
            <TextField
              select
              label={t('common.priority')}
              value={form.priorityRank}
              onChange={(e) => setForm({ ...form, priorityRank: Number(e.target.value) })}
              sx={{ minWidth: 140 }}
            >
              {[0, 1, 2, 3, 4].map((p) => (
                <MenuItem key={p} value={p}>
                  {p}
                </MenuItem>
              ))}
            </TextField>
          ) : (
            <TextField
              type="number"
              label={t('rules.priorityShift')}
              value={form.priorityShift}
              onChange={(e) => setForm({ ...form, priorityShift: Number(e.target.value) })}
              sx={{ width: 160 }}
            />
          )}
          <TextField
            type="number"
            label={t('rules.confidenceInput')}
            value={form.confidence}
            onChange={(e) => setForm({ ...form, confidence: Number(e.target.value) })}
            slotProps={{ htmlInput: { step: 0.01, min: 0, max: 1 } }}
            sx={{ width: 160 }}
          />
        </Stack>
        <TextField
          label={t('assessments.recommendation')}
          multiline
          minRows={2}
          value={form.recommendationUa}
          onChange={(e) => setForm({ ...form, recommendationUa: e.target.value })}
        />
        <TextField
          label={t('common.explain')}
          multiline
          minRows={2}
          value={form.explanationUa}
          onChange={(e) => setForm({ ...form, explanationUa: e.target.value })}
        />

        <Typography variant="subtitle1" sx={{ fontWeight: 500 }}>
          {t('rules.conditions')}
        </Typography>
        {conditions.map((c, i) => (
          <Stack key={i} direction="row" spacing={1} sx={{ alignItems: 'center' }}>
            <TextField size="small" label={t('rules.fact')} value={c.factCode ?? ''} onChange={(e) => setCondition(i, { factCode: e.target.value })} />
            <TextField
              select
              size="small"
              label={t('rules.operator')}
              value={c.operator ?? '='}
              onChange={(e) => setCondition(i, { operator: e.target.value })}
              sx={{ width: 110 }}
            >
              {operators.map((op) => (
                <MenuItem key={op} value={op}>
                  {op}
                </MenuItem>
              ))}
            </TextField>
            <TextField size="small" label={t('rules.value')} value={c.value ?? ''} onChange={(e) => setCondition(i, { value: e.target.value })} />
            <IconButton aria-label={t('rules.removeCondition', { n: i + 1 })} onClick={() => setConditions((list) => list.filter((_, j) => j !== i))}>
              ✕
            </IconButton>
          </Stack>
        ))}
        <Box>
          <Button onClick={() => setConditions((list) => [...list, { factCode: '', operator: '=', value: '' }])}>
            {t('rules.addCondition')}
          </Button>
        </Box>

        <Box>
          <Button type="submit" variant="contained" disabled={save.isPending}>
            {save.isPending ? t('rules.saving') : t('rules.save')}
          </Button>
        </Box>
      </Stack>
    </Paper>
  )
}
