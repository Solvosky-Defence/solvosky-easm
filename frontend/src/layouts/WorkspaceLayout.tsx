import {
  FileSignature,
  FileText,
  Gavel,
  LayoutDashboard,
  ListChecks,
  ScrollText,
  Settings,
  ShieldAlert,
  Users,
} from 'lucide-react'
import { useState } from 'react'
import { Outlet, useLocation } from 'react-router'
import { NavSkeleton } from '../components/ui/Skeleton'
import { moduleAccent, moduleIcon, subModuleIcon } from '../config/module-icons'
import type { CatalogStatus, ModuleDefinition } from '../features/catalog/api'
import { allowedItems, organisationStatus, PERMISSIONS } from '../features/workspace/access'
import { useMe, useWorkspaceModules } from '../features/workspace/api'
import { describeError } from '../lib/api/errors'
import { DEFAULT_TIME_ZONE } from '../lib/datetime'
import { AppHeader } from './AppHeader'
import { NavGroup, NavItemLink, NavSection, SidebarShell, SubNavLink } from './Sidebar'
import type { NavItem } from './Sidebar'

const overviewItems: NavItem[] = [
  { to: '/app', label: 'Dashboard', icon: LayoutDashboard, accent: 'primary', end: true },
  { to: '/app/findings', label: 'Findings', icon: ShieldAlert, accent: 'critical' },
]

// Operations pages are fixed product pages (not catalogue modules). Each is shown only with its permission
// from GET /me (FR-ROLE-06); the API checks the permission again on every request.
const operationsItems: (NavItem & { permission?: string })[] = [
  {
    to: '/app/ops/watch-list',
    label: 'Watch List',
    icon: ListChecks,
    accent: 'cyan',
    permission: PERMISSIONS.watchListView,
  },
  {
    to: '/app/ops/users',
    label: 'Users',
    icon: Users,
    accent: 'emerald',
    permission: PERMISSIONS.usersAnalystCreate,
  },
  {
    to: '/app/ops/reports',
    label: 'Reports',
    icon: FileText,
    accent: 'violet',
    permission: PERMISSIONS.reportsGenerate,
  },
  {
    to: '/app/ops/takedowns',
    label: 'Takedown Requests',
    icon: Gavel,
    accent: 'primary',
    permission: PERMISSIONS.takedownsCreate,
  },
  {
    to: '/app/ops/power-of-attorney',
    label: 'Power of Attorney',
    icon: FileSignature,
    accent: 'high',
    permission: PERMISSIONS.poaUpload,
  },
  {
    to: '/app/ops/audit-log',
    label: 'Audit Log',
    icon: ScrollText,
    accent: 'amber',
    permission: PERMISSIONS.auditView,
  },
  { to: '/app/ops/settings', label: 'Settings', icon: Settings, accent: 'muted' },
]

function statusBadge(status: CatalogStatus): string | undefined {
  if (status === 'ComingSoon') return 'Soon'
  if (status === 'Beta') return 'Beta'
  return undefined
}

function activeModuleKey(pathname: string): string | undefined {
  const match = /^\/app\/m\/([^/]+)/.exec(pathname)
  return match?.[1]
}

/**
 * Organisation workspace layout (SRS 5, FR-UI-04/05). The module menu shows only the organisation's subscribed
 * modules (GET /workspace/modules); operations pages follow the user's permissions (GET /me).
 */
export function WorkspaceLayout() {
  const { data: modules, isPending, error } = useWorkspaceModules()
  const { data: me } = useMe()
  const { pathname } = useLocation()
  const currentModule = activeModuleKey(pathname)

  // One module open at a time; opening follows navigation, the user can still open/close by hand.
  const [openModule, setOpenModule] = useState<string | undefined>(currentModule)
  const [lastModule, setLastModule] = useState<string | undefined>(currentModule)
  if (currentModule !== lastModule) {
    setLastModule(currentModule)
    if (currentModule) setOpenModule(currentModule)
  }

  return (
    <div className="flex h-screen gap-3 overflow-hidden bg-background p-3">
      <SidebarShell tagline="Defender" footer="SolvoSky Defender EASM · authorised use only">
        <NavSection title="Overview">
          {overviewItems.map((item) => (
            <NavItemLink key={item.to} item={item} />
          ))}
        </NavSection>

        <NavSection title="Security modules">
          {isPending && (
            <li>
              <NavSkeleton items={6} />
            </li>
          )}
          {error && <li className="px-2 text-xs text-critical">{describeError(error)}</li>}
          {modules?.map((module) => (
            <ModuleNav
              key={module.code}
              module={module}
              open={openModule === module.routeKey}
              active={currentModule === module.routeKey}
              onToggle={() =>
                setOpenModule((key) => (key === module.routeKey ? undefined : module.routeKey))
              }
            />
          ))}
        </NavSection>

        <NavSection title="Operations">
          {allowedItems(operationsItems, me).map((item) => (
            <NavItemLink key={item.to} item={item} />
          ))}
        </NavSection>
      </SidebarShell>

      <div className="app-canvas flex min-w-0 flex-1 flex-col overflow-hidden rounded-3xl border border-border bg-card shadow-[0_18px_40px_-28px_rgb(0_0_0/0.45)]">
        <AppHeader
          context={me?.organization?.name ?? 'Organisation workspace'}
          status={organisationStatus(me)}
        />
        <main className="min-w-0 flex-1 overflow-y-auto px-6 py-5">
          {/* Drawn again when the display time zone changes, so no table keeps times in the old zone. */}
          <Outlet key={me?.timeZone ?? DEFAULT_TIME_ZONE} />
        </main>
      </div>
    </div>
  )
}

function ModuleNav({
  module,
  open,
  active,
  onToggle,
}: {
  module: ModuleDefinition
  open: boolean
  active: boolean
  onToggle: () => void
}) {
  const accent = moduleAccent(module.iconKey)
  return (
    <NavGroup
      label={module.name}
      icon={moduleIcon(module.iconKey)}
      accent={accent}
      badge={statusBadge(module.status)}
      open={open}
      active={active}
      onToggle={onToggle}
    >
      {module.subModules.length === 0 ? (
        <SubNavLink
          to={`/app/m/${module.routeKey}`}
          label="Overview"
          icon={moduleIcon(module.iconKey)}
          accent={accent}
        />
      ) : (
        module.subModules.map((sub) => (
          <SubNavLink
            key={sub.code}
            to={`/app/m/${module.routeKey}/${sub.routeKey}`}
            label={sub.name}
            badge={statusBadge(sub.status)}
            icon={subModuleIcon(sub.code)}
            accent={accent}
          />
        ))
      )}
    </NavGroup>
  )
}
