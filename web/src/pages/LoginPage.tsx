import { Alert, Box, Button, Link, Paper, Stack, TextField, Typography } from '@mui/material'
import { useEffect, useState, type FormEvent } from 'react'
import { Link as RouterLink, useLocation, useNavigate } from 'react-router'
import { useAuth } from '../auth/AuthContext'

const emailPattern = /^[^\s@]+@[^\s@]+\.[^\s@]+$/

export function LoginPage() {
  const { status, login } = useAuth()
  const navigate = useNavigate()
  const from = (useLocation().state as { from?: string } | null)?.from ?? '/'

  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [submitted, setSubmitted] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  // Signed in (now or already): go back to the page that asked for the login.
  useEffect(() => {
    if (status === 'signedIn') navigate(from, { replace: true })
  }, [status, from, navigate])

  const emailError = submitted && !emailPattern.test(email) ? 'Введіть коректний e-mail.' : null
  const passwordError = submitted && password.length === 0 ? 'Введіть пароль.' : null

  async function handleSubmit(event: FormEvent) {
    event.preventDefault()
    setSubmitted(true)
    if (!emailPattern.test(email) || password.length === 0) return

    setBusy(true)
    setError(await login(email, password))
    setBusy(false)
  }

  return (
    <Box sx={{ display: 'flex', justifyContent: 'center', mt: 6 }}>
      <Paper sx={{ p: 4, width: '100%', maxWidth: 420 }}>
        <Typography variant="h5" gutterBottom>
          Вхід
        </Typography>
        <Box component="form" noValidate onSubmit={(e) => void handleSubmit(e)}>
          <Stack spacing={2}>
            {error && <Alert severity="error">{error}</Alert>}
            <TextField
              label="E-mail"
              type="email"
              autoComplete="username"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              error={!!emailError}
              helperText={emailError}
            />
            <TextField
              label="Пароль"
              type="password"
              autoComplete="current-password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              error={!!passwordError}
              helperText={passwordError}
            />
            <Button type="submit" variant="contained" disabled={busy}>
              {busy ? 'Вхід…' : 'Увійти'}
            </Button>
            <Typography variant="body2">
              Немає облікового запису?{' '}
              <Link component={RouterLink} to="/register">
                Зареєструватися
              </Link>
            </Typography>
          </Stack>
        </Box>
      </Paper>
    </Box>
  )
}
