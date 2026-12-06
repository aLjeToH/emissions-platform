import { Alert } from '@mui/material'

export function ForbiddenPage() {
  return <Alert severity="warning">У вас немає доступу до цієї сторінки.</Alert>
}

export function NotFoundPage() {
  return <Alert severity="info">Сторінку не знайдено.</Alert>
}
