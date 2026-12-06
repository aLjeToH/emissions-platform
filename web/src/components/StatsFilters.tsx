import { Autocomplete, MenuItem, Stack, TextField } from '@mui/material'
import { useTranslation } from 'react-i18next'
import { useCountries, usePollutants } from '../api/reference'
import { useNames } from '../i18n/names'
import type { useStatsFilters } from './useStatsFilters'

export function StatsFilters({ filters }: { filters: ReturnType<typeof useStatsFilters> }) {
  const { t } = useTranslation()
  const names = useNames()
  const { values, update, years } = filters
  const pollutants = usePollutants().data ?? []
  const countries = useCountries().data ?? []
  const selectedPollutant = pollutants.find((p) => p.code === values.pollutant) ?? null

  return (
    <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2} sx={{ mb: 3 }}>
      <TextField
        select
        label={t('common.year')}
        value={values.year ?? ''}
        onChange={(e) => update({ year: Number(e.target.value) })}
        sx={{ minWidth: 120 }}
      >
        {years.map((year) => (
          <MenuItem key={year} value={year}>
            {year}
          </MenuItem>
        ))}
      </TextField>
      <Autocomplete
        options={pollutants}
        value={selectedPollutant}
        onChange={(_, option) => option?.code && update({ pollutant: option.code })}
        getOptionLabel={(option) => option.name ?? option.code ?? ''}
        isOptionEqualToValue={(a, b) => a.code === b.code}
        disableClearable={!!selectedPollutant}
        renderInput={(params) => <TextField {...params} label={t('common.pollutant')} />}
        sx={{ minWidth: 320 }}
      />
      <TextField
        select
        label={t('common.country')}
        value={values.country}
        onChange={(e) => update({ country: e.target.value })}
        slotProps={{ inputLabel: { shrink: true }, select: { displayEmpty: true } }}
        sx={{ minWidth: 200 }}
      >
        <MenuItem value="">{t('common.allCountries')}</MenuItem>
        {countries.map((c) => (
          <MenuItem key={c.code} value={c.code ?? ''}>
            {names.country(c.code, c.name)}
          </MenuItem>
        ))}
      </TextField>
    </Stack>
  )
}
