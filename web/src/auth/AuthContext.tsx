import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react'
import { api, problemTitle, refreshAccessToken, tokenStore, type Schemas } from '../api/client'

export type Role = 'Analyst' | 'Admin'
type User = Schemas['CurrentUserDto']
type Status = 'restoring' | 'signedIn' | 'signedOut'

interface AuthState {
  status: Status
  user: User | null
  hasRole: (...roles: Role[]) => boolean
  login: (email: string, password: string) => Promise<string | null>
  logout: () => Promise<void>
}

const AuthContext = createContext<AuthState | null>(null)

export function AuthProvider({ children }: { children: ReactNode }) {
  const [status, setStatus] = useState<Status>('restoring')
  const [user, setUser] = useState<User | null>(null)

  const loadUser = useCallback(async () => {
    const { data } = await api.GET('/api/v1/auth/me')
    setUser(data ?? null)
    setStatus(data ? 'signedIn' : 'signedOut')
  }, [])

  // After a page reload the access token is gone; the HttpOnly cookie may still be valid.
  useEffect(() => {
    void (async () => {
      if (await refreshAccessToken()) {
        await loadUser()
      } else {
        setStatus('signedOut')
      }
    })()
  }, [loadUser])

  useEffect(
    () =>
      tokenStore.onSessionEnded(() => {
        setUser(null)
        setStatus('signedOut')
      }),
    [],
  )

  const login = useCallback(
    async (email: string, password: string) => {
      const { data, error } = await api.POST('/api/v1/auth/login', {
        body: { email, password, useRefreshCookie: true },
      })
      if (!data) {
        return problemTitle(error, 'Login failed.')
      }
      tokenStore.set(data.accessToken ?? null)
      await loadUser()
      return null
    },
    [loadUser],
  )

  const logout = useCallback(async () => {
    await api.POST('/api/v1/auth/logout', {})
    tokenStore.set(null)
    setUser(null)
    setStatus('signedOut')
  }, [])

  const value = useMemo<AuthState>(
    () => ({
      status,
      user,
      hasRole: (...roles) => !!user && roles.some((role) => (user.roles ?? []).includes(role)),
      login,
      logout,
    }),
    [status, user, login, logout],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}

// eslint-disable-next-line react-refresh/only-export-components
export function useAuth(): AuthState {
  const context = useContext(AuthContext)
  if (!context) throw new Error('useAuth must be used inside <AuthProvider>')
  return context
}
