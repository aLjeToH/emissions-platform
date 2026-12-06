import { Box, CircularProgress } from '@mui/material'
import type { ReactNode } from 'react'
import { Navigate, useLocation } from 'react-router'
import { useAuth, type Role } from './AuthContext'

/**
 * Protects a route on the client: signed-out users go to the login page, users without
 * the role see 403. The API checks the token and the role again on every request.
 */
export function RequireRole({ roles, children }: { roles: Role[]; children: ReactNode }) {
  const { status, hasRole } = useAuth()
  const location = useLocation()

  if (status === 'restoring') {
    return (
      <Box sx={{ display: 'flex', justifyContent: 'center', mt: 8 }}>
        <CircularProgress />
      </Box>
    )
  }

  if (status === 'signedOut') {
    return <Navigate to="/login" replace state={{ from: location.pathname }} />
  }

  return hasRole(...roles) ? children : <Navigate to="/forbidden" replace />
}
