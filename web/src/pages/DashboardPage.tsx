import { Alert, Box, Paper, Typography, useTheme } from '@mui/material'
import { useQuery } from '@tanstack/react-query'
import { useNavigate } from 'react-router'
import {
  Bar,
  BarChart,
  CartesianGrid,
  LabelList,
  type LabelProps,
  Line,
  LineChart,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts'
import { api, unwrap } from '../api/client'
import { useCountries, usePollutants } from '../api/reference'
import { ChartCard } from '../components/ChartCard'
import { StatsFilters } from '../components/StatsFilters'
import { useStatsFilters } from '../components/useStatsFilters'
import { formatPercent, formatTonnes, truncate } from '../format'

const axisTick = { fontSize: 12 }
// Category labels on one line: Recharts wraps tick text to the axis width otherwise.
const categoryTick = { fontSize: 12, width: 400 }

/** Value at the end of a horizontal bar, on one line (the default label wraps on spaces). */
function valueLabel(format: (value: number) => string) {
  return function ValueLabel(props: LabelProps) {
    const x = Number(props.x) + Number(props.width) + 6
    const y = Number(props.y) + Number(props.height) / 2
    return (
      <text x={x} y={y} dy={4} fontSize={12} fill="currentColor">
        {format(Number(props.value))}
      </text>
    )
  }
}

export function DashboardPage() {
  const filters = useStatsFilters()
  const { year, pollutant, country } = filters.values
  const countryParam = country || undefined
  const theme = useTheme()
  const navigate = useNavigate()
  const color = theme.palette.primary.main

  const pollutantName = usePollutants().data?.find((p) => p.code === pollutant)?.name ?? pollutant
  const countryName = useCountries().data?.find((c) => c.code === country)?.name

  const topEmitters = useQuery({
    queryKey: ['stats', 'top-emitters', year, pollutant, country],
    queryFn: () =>
      unwrap(
        api.GET('/api/v1/stats/top-emitters', {
          params: { query: { Year: year, Pollutant: pollutant, Country: countryParam, Limit: 10 } },
        }),
      ),
    enabled: year !== undefined,
  })

  const sectorShare = useQuery({
    queryKey: ['stats', 'sector-share', year, pollutant, country],
    queryFn: () =>
      unwrap(
        api.GET('/api/v1/stats/sector-share', {
          params: { query: { Year: year, Pollutant: pollutant, Country: countryParam } },
        }),
      ),
    enabled: year !== undefined,
  })

  const trend = useQuery({
    queryKey: ['stats', 'country-trend', pollutant, country],
    queryFn: () =>
      unwrap(
        api.GET('/api/v1/stats/country-trend', {
          params: { query: { Country: country, Pollutant: pollutant } },
        }),
      ),
    enabled: !!country,
  })

  const where = countryName ?? 'усі країни'
  const topData = (topEmitters.data ?? []).map((row) => ({
    ...row,
    label: truncate(row.facilityName || `#${row.facilityId}`, 34),
  }))

  const sectorData = (sectorShare.data ?? []).map((row) => ({ ...row, label: truncate(row.sectorName ?? '', 34) }))

  return (
    <>
      <Typography variant="h4" gutterBottom>
        Огляд викидів
      </Typography>
      <StatsFilters filters={filters} />

      <Box sx={{ display: 'grid', gap: 3, gridTemplateColumns: { xs: '1fr', lg: '1fr 1fr' } }}>
        <ChartCard
          title="Топ-10 підприємств"
          subtitle={`${pollutantName}, ${year ?? ''}, ${where}. Натисніть на стовпчик, щоб відкрити картку.`}
          isLoading={topEmitters.isLoading}
          error={topEmitters.error}
          isEmpty={topData.length === 0}
          height={420}
        >
          <ResponsiveContainer>
            <BarChart data={topData} layout="vertical" margin={{ right: 72 }}>
              <CartesianGrid horizontal={false} strokeDasharray="3 3" />
              <XAxis type="number" tickFormatter={formatTonnes} tick={axisTick} />
              <YAxis type="category" dataKey="label" width={230} tick={categoryTick} />
              <Tooltip
                formatter={(value) => [formatTonnes(Number(value)), 'Викиди']}
                labelFormatter={(_, payload) => {
                  const row = payload?.[0]?.payload as (typeof topData)[number] | undefined
                  return row ? `${row.facilityName} (${row.countryName})` : ''
                }}
              />
              <Bar
                dataKey="releaseKg"
                fill={color}
                radius={[0, 4, 4, 0]}
                cursor="pointer"
                onClick={(entry) => {
                  const id = (entry.payload as (typeof topData)[number] | undefined)?.facilityId
                  if (id) void navigate(`/facilities/${id}`)
                }}
              >
                <LabelList dataKey="releaseKg" content={valueLabel(formatTonnes)} />
              </Bar>
            </BarChart>
          </ResponsiveContainer>
        </ChartCard>

        <ChartCard
          title="Частка секторів"
          subtitle={`${pollutantName}, ${year ?? ''}, ${where}`}
          isLoading={sectorShare.isLoading}
          error={sectorShare.error}
          isEmpty={(sectorShare.data ?? []).length === 0}
          height={420}
        >
          <ResponsiveContainer>
            <BarChart data={sectorData} layout="vertical" margin={{ right: 56 }}>
              <CartesianGrid horizontal={false} strokeDasharray="3 3" />
              <XAxis type="number" unit=" %" tick={axisTick} />
              <YAxis
                type="category"
                dataKey="label"
                width={230}
                tick={categoryTick}
              />
              <Tooltip
                formatter={(value, _, item) => [
                  `${formatPercent(Number(value))} (${formatTonnes((item.payload as { releaseKg?: number }).releaseKg)})`,
                  'Частка',
                ]}
              />
              <Bar dataKey="sharePercent" fill={color} radius={[0, 4, 4, 0]}>
                <LabelList dataKey="sharePercent" content={valueLabel(formatPercent)} />
              </Bar>
            </BarChart>
          </ResponsiveContainer>
        </ChartCard>
      </Box>

      <Box sx={{ mt: 3 }}>
        {country ? (
          <ChartCard
            title={`Динаміка: ${countryName ?? country}`}
            subtitle={`${pollutantName}, сумарні викиди підприємств за роками`}
            isLoading={trend.isLoading}
            error={trend.error}
            isEmpty={(trend.data ?? []).length === 0}
            height={320}
          >
            <ResponsiveContainer>
              <LineChart data={trend.data} margin={{ top: 8, right: 24 }}>
                <CartesianGrid vertical={false} strokeDasharray="3 3" />
                <XAxis dataKey="year" tick={axisTick} />
                <YAxis tickFormatter={formatTonnes} width={90} tick={axisTick} />
                <Tooltip
                  formatter={(value, _, item) => [
                    `${formatTonnes(Number(value))}, підприємств: ${(item.payload as { facilityCount?: number }).facilityCount ?? 0}`,
                    'Викиди',
                  ]}
                />
                <Line dataKey="releaseKg" stroke={color} strokeWidth={2} dot={{ r: 4 }} activeDot={{ r: 6 }} />
              </LineChart>
            </ResponsiveContainer>
          </ChartCard>
        ) : (
          <Paper sx={{ p: 2 }}>
            <Typography variant="h6">Динаміка за роками</Typography>
            <Alert severity="info" sx={{ mt: 1 }}>
              Оберіть країну у фільтрі, щоб побачити динаміку викидів.
            </Alert>
          </Paper>
        )}
      </Box>
    </>
  )
}
