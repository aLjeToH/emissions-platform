import { AppBar, Box, Button, Container, Toolbar, Typography } from '@mui/material'
import { NavLink, Outlet, useNavigate } from 'react-router'
import { useAuth, type Role } from '../auth/AuthContext'

interface NavItem {
  to: string
  label: string
  roles?: Role[] // empty = everyone
}

// The menu shows only what the user's roles allow; the API enforces the same rules.
const navItems: NavItem[] = [
  { to: '/', label: 'Огляд' },
  { to: '/map', label: 'Мапа' },
  { to: '/facilities', label: 'Підприємства' },
  { to: '/assessments', label: 'Оцінки', roles: ['Analyst', 'Admin'] },
  { to: '/analysis-runs', label: 'Запуски аналізу', roles: ['Analyst', 'Admin'] },
  { to: '/rules', label: 'База знань', roles: ['Admin'] },
  { to: '/audit', label: 'Журнал змін', roles: ['Admin'] },
  { to: '/users', label: 'Користувачі', roles: ['Admin'] },
]

export function AppLayout() {
  const { user, hasRole, logout } = useAuth()
  const navigate = useNavigate()
  const visible = navItems.filter((item) => !item.roles || hasRole(...item.roles))

  return (
    <>
      <AppBar position="sticky" color="primary">
        <Toolbar sx={{ gap: 1, flexWrap: 'wrap' }}>
          <Typography variant="h6" sx={{ mr: 2, whiteSpace: 'nowrap' }}>
            Викиди ЄС
          </Typography>
          <Box component="nav" sx={{ display: 'flex', flexWrap: 'wrap', gap: 0.5, flexGrow: 1 }}>
            {visible.map((item) => (
              <Button
                key={item.to}
                component={NavLink}
                to={item.to}
                end={item.to === '/'}
                color="inherit"
                sx={{ '&.active': { bgcolor: 'rgba(255,255,255,0.18)' } }}
              >
                {item.label}
              </Button>
            ))}
          </Box>
          {user ? (
            <>
              <Typography variant="body2" sx={{ opacity: 0.85 }}>
                {user.email}
              </Typography>
              <Button color="inherit" onClick={() => void logout().then(() => navigate('/'))}>
                Вийти
              </Button>
            </>
          ) : (
            <Button color="inherit" component={NavLink} to="/login">
              Увійти
            </Button>
          )}
        </Toolbar>
      </AppBar>
      <Container maxWidth="xl" sx={{ py: 3 }}>
        <Outlet />
      </Container>
    </>
  )
}
