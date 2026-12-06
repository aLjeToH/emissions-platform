import { createBrowserRouter } from 'react-router'
import { RequireRole } from './auth/RequireRole'
import { AppLayout } from './layout/AppLayout'
import { DashboardPage } from './pages/DashboardPage'
import { LoginPage } from './pages/LoginPage'
import { MapPage } from './pages/MapPage'
import { RegisterPage } from './pages/RegisterPage'
import { UsersPage } from './pages/UsersPage'
import { AuditPage } from './pages/rules/AuditPage'
import { RulePage } from './pages/rules/RulePage'
import { RulesPage } from './pages/rules/RulesPage'
import { AnalysisRunsPage } from './pages/AnalysisRunsPage'
import { AssessmentPage } from './pages/assessments/AssessmentPage'
import { AssessmentsPage } from './pages/assessments/AssessmentsPage'
import { FacilitiesPage } from './pages/facilities/FacilitiesPage'
import { FacilityPage } from './pages/facilities/FacilityPage'
import { ForbiddenPage, NotFoundPage } from './pages/StatusPages'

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
            <AssessmentsPage />
          </RequireRole>
        ),
      },
      {
        path: '/assessments/:facilityId/:pollutant/:year',
        element: (
          <RequireRole roles={['Analyst', 'Admin']}>
            <AssessmentPage />
          </RequireRole>
        ),
      },
      {
        path: '/analysis-runs',
        element: (
          <RequireRole roles={['Analyst', 'Admin']}>
            <AnalysisRunsPage />
          </RequireRole>
        ),
      },
      {
        path: '/rules',
        element: (
          <RequireRole roles={['Admin']}>
            <RulesPage />
          </RequireRole>
        ),
      },
      {
        path: '/rules/:id',
        element: (
          <RequireRole roles={['Admin']}>
            <RulePage />
          </RequireRole>
        ),
      },
      {
        path: '/audit',
        element: (
          <RequireRole roles={['Admin']}>
            <AuditPage />
          </RequireRole>
        ),
      },
      {
        path: '/users',
        element: (
          <RequireRole roles={['Admin']}>
            <UsersPage />
          </RequireRole>
        ),
      },
      { path: '/login', element: <LoginPage /> },
      { path: '/register', element: <RegisterPage /> },
      { path: '/forbidden', element: <ForbiddenPage /> },
      { path: '*', element: <NotFoundPage /> },
    ],
  },
])
