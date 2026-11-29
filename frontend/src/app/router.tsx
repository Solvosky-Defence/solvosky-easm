import { createBrowserRouter, Navigate } from 'react-router'
import { AdminLayout } from '../layouts/AdminLayout'
import { AuthLayout } from '../layouts/AuthLayout'
import { WorkspaceLayout } from '../layouts/WorkspaceLayout'
import { NotFoundPage, RouteErrorPage } from '../pages/ErrorPages'

// Routes (docs/foundation/15 → "Routing"). Pages are lazy-loaded so the first load stays small.
// Route guards (RequireAuth, RequireRole, RequireModule) are added in Phase B; the API enforces access regardless.
export const router = createBrowserRouter([
  { path: '/', element: <Navigate to="/app" replace /> },
  {
    element: <AuthLayout />,
    errorElement: <RouteErrorPage />,
    children: [
      {
        path: '/login',
        lazy: () => import('../pages/auth/LoginPage').then((m) => ({ Component: m.LoginPage })),
      },
    ],
  },
  {
    path: '/app',
    element: <WorkspaceLayout />,
    errorElement: <RouteErrorPage />,
    children: [
      {
        index: true,
        lazy: () =>
          import('../pages/workspace/DashboardPage').then((m) => ({ Component: m.DashboardPage })),
      },
      {
        path: 'findings',
        lazy: () =>
          import('../pages/workspace/PlaceholderPages').then((m) => ({
            Component: m.FindingsPage,
          })),
      },
      {
        path: 'm/:moduleKey/:subKey?',
        lazy: () =>
          import('../pages/workspace/ModulePage').then((m) => ({ Component: m.ModulePage })),
      },
      {
        path: 'ops/:pageKey',
        lazy: () =>
          import('../pages/workspace/PlaceholderPages').then((m) => ({
            Component: m.OperationsPage,
          })),
      },
    ],
  },
  {
    path: '/admin',
    element: <AdminLayout />,
    errorElement: <RouteErrorPage />,
    children: [
      {
        index: true,
        lazy: () =>
          import('../pages/admin/AdminPages').then((m) => ({ Component: m.AdminOverviewPage })),
      },
      {
        path: ':section',
        lazy: () =>
          import('../pages/admin/AdminPages').then((m) => ({ Component: m.AdminSectionPage })),
      },
    ],
  },
  { path: '*', element: <NotFoundPage /> },
])
