import { createBrowserRouter, Navigate } from 'react-router'
import { RequireSession } from '../features/auth/RequireSession'
import { AdminLayout } from '../layouts/AdminLayout'
import { AuthLayout } from '../layouts/AuthLayout'
import { WorkspaceLayout } from '../layouts/WorkspaceLayout'
import { NotFoundPage, RouteErrorPage } from '../pages/ErrorPages'

// Routes (docs/foundation/15 → "Routing"). Pages are lazy-loaded so the first load stays small.
// RequireSession only decides what to show; the API enforces access on every request regardless.
export const router = createBrowserRouter([
  { path: '/', element: <Navigate to="/app" replace /> },
  {
    element: <AuthLayout />,
    errorElement: <RouteErrorPage />,
    children: [
      {
        path: '/login',
        lazy: () =>
          import('../pages/auth/LoginPage').then((m) => ({ Component: m.CustomerLoginPage })),
      },
      {
        path: '/admin/login',
        lazy: () =>
          import('../pages/auth/LoginPage').then((m) => ({ Component: m.AdminLoginPage })),
      },
      {
        path: '/forgot-password',
        lazy: () =>
          import('../pages/auth/PasswordResetPages').then((m) => ({
            Component: m.ForgotPasswordPage,
          })),
      },
      {
        path: '/reset-password',
        lazy: () =>
          import('../pages/auth/PasswordResetPages').then((m) => ({
            Component: m.ResetPasswordPage,
          })),
      },
    ],
  },
  {
    path: '/app',
    element: (
      <RequireSession area="workspace">
        <WorkspaceLayout />
      </RequireSession>
    ),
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
          import('../pages/workspace/FindingsPage').then((m) => ({ Component: m.FindingsPage })),
      },
      {
        path: 'm/:moduleKey/:subKey?',
        lazy: () =>
          import('../pages/workspace/ModulePage').then((m) => ({ Component: m.ModulePage })),
      },
      {
        path: 'ops/watch-list',
        lazy: () =>
          import('../pages/workspace/WatchListPage').then((m) => ({ Component: m.WatchListPage })),
      },
      {
        path: 'ops/watch-list/:id',
        lazy: () =>
          import('../pages/workspace/WatchListAssetPage').then((m) => ({
            Component: m.WatchListAssetPage,
          })),
      },
      {
        path: 'ops/spider-map',
        lazy: () =>
          import('../pages/workspace/SpiderMapPage').then((m) => ({ Component: m.SpiderMapPage })),
      },
      {
        path: 'ops/users',
        lazy: () => import('../pages/workspace/TeamPage').then((m) => ({ Component: m.TeamPage })),
      },
      { path: 'ops/audit-log', element: <Navigate to="/app/ops/audit-log/admin" replace /> },
      {
        path: 'ops/audit-log/admin',
        lazy: () =>
          import('../pages/workspace/AuditLogPages').then((m) => ({
            Component: m.AdminActivityPage,
          })),
      },
      {
        path: 'ops/audit-log/users',
        lazy: () =>
          import('../pages/workspace/AuditLogPages').then((m) => ({
            Component: m.UserActivityPage,
          })),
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
    element: (
      <RequireSession area="admin">
        <AdminLayout />
      </RequireSession>
    ),
    errorElement: <RouteErrorPage />,
    children: [
      {
        index: true,
        lazy: () =>
          import('../pages/admin/OverviewPage').then((m) => ({ Component: m.AdminOverviewPage })),
      },
      {
        path: 'organizations',
        lazy: () =>
          import('../pages/admin/OrganizationsPage').then((m) => ({
            Component: m.OrganizationsPage,
          })),
      },
      {
        path: 'organizations/:orgId',
        lazy: () =>
          import('../pages/admin/OrganizationDetailPage').then((m) => ({
            Component: m.OrganizationDetailPage,
          })),
      },
      {
        path: 'users',
        lazy: () => import('../pages/admin/ModulePages').then((m) => ({ Component: m.UsersPage })),
      },
      {
        path: 'identifiers',
        lazy: () =>
          import('../pages/admin/ModulePages').then((m) => ({ Component: m.IdentifiersPage })),
      },
      {
        path: 'subscriptions',
        lazy: () =>
          import('../pages/admin/ModulePages').then((m) => ({ Component: m.SubscriptionsPage })),
      },
      {
        path: 'takedowns',
        lazy: () =>
          import('../pages/admin/ModulePages').then((m) => ({ Component: m.TakedownsPage })),
      },
      {
        path: 'activity',
        lazy: () =>
          import('../pages/admin/ModulePages').then((m) => ({ Component: m.ActivityPage })),
      },
      {
        path: 'scans',
        lazy: () => import('../pages/admin/ScansPage').then((m) => ({ Component: m.ScansPage })),
      },
      {
        path: 'settings',
        lazy: () =>
          import('../pages/admin/PlatformSettingsPage').then((m) => ({
            Component: m.PlatformSettingsPage,
          })),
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
