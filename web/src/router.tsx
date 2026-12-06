import { createBrowserRouter } from 'react-router'
import { RequireRole } from './auth/RequireRole'
import { AppLayout } from './layout/AppLayout'
import { DashboardPage } from './pages/DashboardPage'
import { LoginPage } from './pages/LoginPage'
import { MapPage } from './pages/MapPage'
import { FacilitiesPage } from './pages/facilities/FacilitiesPage'
import { FacilityPage } from './pages/facilities/FacilityPage'
import { ComingSoon, ForbiddenPage, NotFoundPage } from './pages/StatusPages'

export const router = createBrowserRouter([
  {
    element: <AppLayout />,
    children: [
      { path: '/', element: <DashboardPage /> },
      { path: '/map', element: <MapPage /> },
      { path: '/facilities', element: <FacilitiesPage /> },
      { path: '/facilities/:id', element: <FacilityPage /> },
      {
        path: '/assessments',
        element: (
          <RequireRole roles={['Analyst', 'Admin']}>
            <ComingSoon title="Оцінки" />
          </RequireRole>
        ),
      },
      {
        path: '/analysis-runs',
        element: (
          <RequireRole roles={['Analyst', 'Admin']}>
            <ComingSoon title="Запуски аналізу" />
          </RequireRole>
        ),
      },
      {
        path: '/rules',
        element: (
          <RequireRole roles={['Admin']}>
            <ComingSoon title="База знань" />
          </RequireRole>
        ),
      },
      {
        path: '/audit',
        element: (
          <RequireRole roles={['Admin']}>
            <ComingSoon title="Журнал змін" />
          </RequireRole>
        ),
      },
      {
        path: '/users',
        element: (
          <RequireRole roles={['Admin']}>
            <ComingSoon title="Користувачі" />
          </RequireRole>
        ),
      },
      { path: '/login', element: <LoginPage /> },
      { path: '/forbidden', element: <ForbiddenPage /> },
      { path: '*', element: <NotFoundPage /> },
    ],
  },
])
