import { Alert, Typography } from '@mui/material'

/** Page of the plan that is not built yet. */
export function ComingSoon({ title }: { title: string }) {
  return (
    <>
      <Typography variant="h4" gutterBottom>
        {title}
      </Typography>
      <Alert severity="info">This page is part of the next steps of stage 5.</Alert>
    </>
  )
}

export function ForbiddenPage() {
  return <Alert severity="warning">You do not have access to this page.</Alert>
}

export function NotFoundPage() {
  return <Alert severity="info">Page not found.</Alert>
}
