import { Alert, Box, Button, Link, Paper, Stack, TextField, Typography } from '@mui/material'
import { useState, type FormEvent } from 'react'
import { Link as RouterLink, Navigate } from 'react-router'
import { api } from '../api/client'
import { useAuth } from '../auth/AuthContext'
import { missingPasswordRules } from './passwordRules'

const emailPattern = /^[^\s@]+@[^\s@]+\.[^\s@]+$/

export function RegisterPage() {
  const { status, login } = useAuth()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [confirm, setConfirm] = useState('')
  const [submitted, setSubmitted] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  if (status === 'signedIn') return <Navigate to="/" replace />

  const missing = missingPasswordRules(password)
  const emailError = submitted && !emailPattern.test(email) ? 'Введіть коректний e-mail.' : null
  const passwordError = submitted && missing.length > 0 ? `Потрібно: ${missing.join(', ')}.` : null
  const confirmError = submitted && confirm !== password ? 'Паролі не збігаються.' : null

  async function handleSubmit(event: FormEvent) {
    event.preventDefault()
    setSubmitted(true)
    if (!emailPattern.test(email) || missing.length > 0 || confirm !== password) return

    setBusy(true)
    setError(null)
    const { response } = await api.POST('/api/v1/auth/register', { body: { email, password } })
    if (response.status === 201) {
      // A new account gets the Analyst role; log in right away (the redirect happens when signed in).
      setError(await login(email, password))
    } else {
      setError(
        response.status === 409
          ? 'Користувач з таким e-mail уже існує.'
          : response.status === 429
            ? 'Забагато спроб. Спробуйте за хвилину.'
            : 'Не вдалося зареєструватися. Перевірте дані.',
      )
    }
    setBusy(false)
  }

  return (
    <Box sx={{ display: 'flex', justifyContent: 'center', mt: 6 }}>
      <Paper sx={{ p: 4, width: '100%', maxWidth: 440 }}>
        <Typography variant="h5" gutterBottom>
          Реєстрація
        </Typography>
        <Typography variant="body2" color="text.secondary" sx={{ mb: 2 }}>
          Новий обліковий запис отримує роль Analyst: доступ до висновків і запуску аналізу.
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
              autoComplete="new-password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              error={!!passwordError}
              helperText={passwordError ?? '8+ символів: мала й велика літери, цифра, спецсимвол.'}
            />
            <TextField
              label="Повторіть пароль"
              type="password"
              autoComplete="new-password"
              value={confirm}
              onChange={(e) => setConfirm(e.target.value)}
              error={!!confirmError}
              helperText={confirmError}
            />
            <Button type="submit" variant="contained" disabled={busy}>
              {busy ? 'Реєстрація…' : 'Зареєструватися'}
            </Button>
            <Typography variant="body2">
              Уже маєте обліковий запис?{' '}
              <Link component={RouterLink} to="/login">
                Увійти
              </Link>
            </Typography>
          </Stack>
        </Box>
      </Paper>
    </Box>
  )
}
