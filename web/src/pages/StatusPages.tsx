import { Alert } from '@mui/material'
import { useTranslation } from 'react-i18next'

export function ForbiddenPage() {
  const { t } = useTranslation()
  return <Alert severity="warning">{t('status.forbidden')}</Alert>
}

export function NotFoundPage() {
  const { t } = useTranslation()
  return <Alert severity="info">{t('status.notFound')}</Alert>
}
