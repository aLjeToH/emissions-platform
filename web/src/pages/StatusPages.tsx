import { Alert, Typography } from '@mui/material'

/** Page of the plan that is not built yet. */
export function ComingSoon({ title }: { title: string }) {
  return (
    <>
      <Typography variant="h4" gutterBottom>
        {title}
      </Typography>
      <Alert severity="info">Ця сторінка ще в розробці.</Alert>
    </>
  )
}

export function ForbiddenPage() {
  return <Alert severity="warning">У вас немає доступу до цієї сторінки.</Alert>
}

export function NotFoundPage() {
  return <Alert severity="info">Сторінку не знайдено.</Alert>
}
