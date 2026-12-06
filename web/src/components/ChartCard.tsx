import { Alert, Box, CircularProgress, Paper, Typography } from '@mui/material'
import type { ReactNode } from 'react'
import { useTranslation } from 'react-i18next'

interface Props {
  title: string
  subtitle?: string
  isLoading: boolean
  error: Error | null
  isEmpty: boolean
  height?: number
  children: ReactNode
}

/** Card around a chart with the loading / error / no-data states in one place. */
export function ChartCard({ title, subtitle, isLoading, error, isEmpty, height = 360, children }: Props) {
  const { t } = useTranslation()
  let body = children
  if (isLoading) {
    body = (
      <Box sx={{ display: 'grid', placeItems: 'center', height: '100%' }}>
        <CircularProgress />
      </Box>
    )
  } else if (error) {
    body = <Alert severity="error">{error.message}</Alert>
  } else if (isEmpty) {
    body = <Alert severity="info">{t('common.noData')}</Alert>
  }

  return (
    <Paper sx={{ p: 2 }}>
      <Typography variant="h6">{title}</Typography>
      {subtitle && (
        <Typography variant="body2" color="text.secondary">
          {subtitle}
        </Typography>
      )}
      <Box sx={{ height, mt: 1 }}>{body}</Box>
    </Paper>
  )
}
