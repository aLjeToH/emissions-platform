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
  { to: '/', label: 'Dashboard' },
  { to: '/map', label: 'Map' },
  { to: '/facilities', label: 'Facilities' },
  { to: '/assessments', label: 'Assessments', roles: ['Analyst', 'Admin'] },
  { to: '/analysis-runs', label: 'Analysis runs', roles: ['Analyst', 'Admin'] },
  { to: '/rules', label: 'Knowledge base', roles: ['Admin'] },
  { to: '/audit', label: 'Audit log', roles: ['Admin'] },
  { to: '/users', label: 'Users', roles: ['Admin'] },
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
            EU Emissions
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
                Log out
              </Button>
            </>
          ) : (
            <Button color="inherit" component={NavLink} to="/login">
              Log in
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
