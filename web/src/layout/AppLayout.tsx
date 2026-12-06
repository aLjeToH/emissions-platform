import { AppBar, Box, Button, Container, ToggleButton, ToggleButtonGroup, Toolbar, Typography } from '@mui/material'
import { useTranslation } from 'react-i18next'
import { NavLink, Outlet, useNavigate } from 'react-router'
import { useAuth, type Role } from '../auth/AuthContext'
import { setLanguage, type Language } from '../i18n'

interface NavItem {
  to: string
  key: 'dashboard' | 'map' | 'facilities' | 'assessments' | 'analysisRuns' | 'rules' | 'audit' | 'users'
  roles?: Role[] // empty = everyone
}

// The menu shows only what the user's roles allow; the API enforces the same rules.
const navItems: NavItem[] = [
  { to: '/', key: 'dashboard' },
  { to: '/map', key: 'map' },
  { to: '/facilities', key: 'facilities' },
  { to: '/assessments', key: 'assessments', roles: ['Analyst', 'Admin'] },
  { to: '/analysis-runs', key: 'analysisRuns', roles: ['Analyst', 'Admin'] },
  { to: '/rules', key: 'rules', roles: ['Admin'] },
  { to: '/audit', key: 'audit', roles: ['Admin'] },
  { to: '/users', key: 'users', roles: ['Admin'] },
]

export function AppLayout() {
  const { t, i18n } = useTranslation()
  const { user, hasRole, logout } = useAuth()
  const navigate = useNavigate()
  const visible = navItems.filter((item) => !item.roles || hasRole(...item.roles))

  return (
    <>
      <AppBar position="sticky" color="primary">
        <Toolbar sx={{ gap: 1, flexWrap: 'wrap' }}>
          <Typography variant="h6" sx={{ mr: 2, whiteSpace: 'nowrap' }}>
            {t('app.title')}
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
                {t(`nav.${item.key}`)}
              </Button>
            ))}
          </Box>
          <ToggleButtonGroup
            size="small"
            exclusive
            value={i18n.language}
            onChange={(_, language: Language | null) => language && setLanguage(language)}
            aria-label={t('app.language')}
            sx={{
              '& .MuiToggleButton-root': { color: 'inherit', borderColor: 'rgba(255,255,255,0.5)', py: 0.25 },
              '& .Mui-selected': { bgcolor: 'rgba(255,255,255,0.25) !important' },
            }}
          >
            <ToggleButton value="uk">УКР</ToggleButton>
            <ToggleButton value="en">EN</ToggleButton>
          </ToggleButtonGroup>
          {user ? (
            <>
              <Typography variant="body2" sx={{ opacity: 0.85 }}>
                {user.email}
              </Typography>
              <Button color="inherit" onClick={() => void logout().then(() => navigate('/'))}>
                {t('nav.logout')}
              </Button>
            </>
          ) : (
            <Button color="inherit" component={NavLink} to="/login">
              {t('nav.login')}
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
