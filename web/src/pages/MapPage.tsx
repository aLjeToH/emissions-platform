import 'leaflet/dist/leaflet.css'
import { Alert, Box, CircularProgress, Paper, Typography, useTheme } from '@mui/material'
import { useQuery } from '@tanstack/react-query'
import { latLngBounds } from 'leaflet'
import { useEffect, useMemo } from 'react'
import { CircleMarker, MapContainer, Popup, TileLayer, Tooltip, useMap } from 'react-leaflet'
import { Link } from 'react-router'
import { api, unwrap, type Schemas } from '../api/client'
import { usePollutants } from '../api/reference'
import { StatsFilters } from '../components/StatsFilters'
import { useStatsFilters } from '../components/useStatsFilters'
import { formatTonnes } from '../format'

type Point = Schemas['MapPointDto']

const minRadius = 3
const maxRadius = 28

/** Circle AREA is proportional to the release, so the radius grows with the square root. */
function radiusScale(points: Point[]) {
  const max = Math.max(...points.map((p) => p.releaseKg ?? 0), 1)
  return (kg: number | undefined) => minRadius + (maxRadius - minRadius) * Math.sqrt((kg ?? 0) / max)
}

/** Zooms the map to the points after every filter change. */
function FitToPoints({ points }: { points: Point[] }) {
  const map = useMap()
  useEffect(() => {
    if (points.length === 0) return
    const bounds = latLngBounds(points.map((p) => [p.latitude ?? 0, p.longitude ?? 0]))
    map.fitBounds(bounds, { padding: [24, 24], maxZoom: 9 })
  }, [map, points])
  return null
}

export function MapPage() {
  const filters = useStatsFilters()
  const { year, pollutant, country } = filters.values
  const color = useTheme().palette.primary.main
  const pollutantName = usePollutants().data?.find((p) => p.code === pollutant)?.name ?? pollutant

  const query = useQuery({
    queryKey: ['stats', 'map', year, pollutant, country],
    queryFn: () =>
      unwrap(
        api.GET('/api/v1/stats/map', {
          params: { query: { Year: year, Pollutant: pollutant, Country: country || undefined } },
        }),
      ),
    enabled: year !== undefined,
  })

  // Big circles first, so small ones are drawn on top and stay clickable.
  const points = useMemo(
    () =>
      (query.data ?? [])
        .filter((p) => p.latitude != null && p.longitude != null)
        .sort((a, b) => (b.releaseKg ?? 0) - (a.releaseKg ?? 0)),
    [query.data],
  )
  const radius = radiusScale(points)

  return (
    <>
      <Typography variant="h4" gutterBottom>
        Мапа підприємств
      </Typography>
      <StatsFilters filters={filters} />

      <Paper sx={{ p: 2 }}>
        <Typography variant="body2" color="text.secondary" sx={{ mb: 1 }}>
          {pollutantName}, {year}: {points.length} підприємств. Площа кола пропорційна викидам; наведіть
          курсор, щоб побачити значення, натисніть — щоб відкрити картку.
        </Typography>
        {query.error && <Alert severity="error">{query.error.message}</Alert>}
        <Box sx={{ position: 'relative', height: '70vh', minHeight: 420 }}>
          {query.isLoading && (
            <Box sx={{ position: 'absolute', inset: 0, zIndex: 1000, display: 'grid', placeItems: 'center' }}>
              <CircularProgress />
            </Box>
          )}
          <MapContainer center={[50, 15]} zoom={4} preferCanvas style={{ height: '100%' }}>
            <TileLayer
              attribution='&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors'
              url="https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png"
            />
            <FitToPoints points={points} />
            {points.map((p) => (
              <CircleMarker
                key={p.facilityId}
                center={[p.latitude!, p.longitude!]}
                radius={radius(p.releaseKg)}
                pathOptions={{ color: '#fff', weight: 1, fillColor: color, fillOpacity: 0.6 }}
              >
                <Tooltip>
                  {p.facilityName || `#${p.facilityId}`}: {formatTonnes(p.releaseKg)}
                </Tooltip>
                <Popup>
                  <strong>{p.facilityName || `#${p.facilityId}`}</strong>
                  <br />
                  {formatTonnes(p.releaseKg)}
                  <br />
                  <Link to={`/facilities/${p.facilityId}`}>Відкрити картку</Link>
                </Popup>
              </CircleMarker>
            ))}
          </MapContainer>
        </Box>
      </Paper>
    </>
  )
}
