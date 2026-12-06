import { createBrowserRouter } from 'react-router'
import { RequireRole } from './auth/RequireRole'
import { AppLayout } from './layout/AppLayout'
import { LoginPage } from './pages/LoginPage'
import { ComingSoon, ForbiddenPage, NotFoundPage } from './pages/StatusPages'

export const router = createBrowserRouter([
  {
    element: <AppLayout />,
    children: [
      { path: '/', element: <ComingSoon title="Dashboard" /> },
      { path: '/map', element: <ComingSoon title="Map" /> },
      { path: '/facilities', element: <ComingSoon title="Facilities" /> },
      {
        path: '/assessments',
        element: (
          <RequireRole roles={['Analyst', 'Admin']}>
            <ComingSoon title="Assessments" />
          </RequireRole>
        ),
      },
      {
        path: '/analysis-runs',
        element: (
          <RequireRole roles={['Analyst', 'Admin']}>
            <ComingSoon title="Analysis runs" />
          </RequireRole>
        ),
      },
      {
        path: '/rules',
        element: (
          <RequireRole roles={['Admin']}>
            <ComingSoon title="Knowledge base" />
          </RequireRole>
        ),
      },
      {
        path: '/audit',
        element: (
          <RequireRole roles={['Admin']}>
            <ComingSoon title="Audit log" />
          </RequireRole>
        ),
      },
      {
        path: '/users',
        element: (
          <RequireRole roles={['Admin']}>
            <ComingSoon title="Users" />
          </RequireRole>
        ),
      },
      { path: '/login', element: <LoginPage /> },
      { path: '/forbidden', element: <ForbiddenPage /> },
      { path: '*', element: <NotFoundPage /> },
    ],
  },
])
