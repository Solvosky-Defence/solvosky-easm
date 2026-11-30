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
import { LoadingState } from '../components/feedback/States'
import { moduleAccent, moduleIcon } from '../config/module-icons'
import { useModuleRegistry } from '../features/catalog/api'
import type { CatalogStatus, ModuleDefinition } from '../features/catalog/api'
import { describeError } from '../lib/api/errors'
import { AppHeader } from './AppHeader'
import { NavGroup, NavItemLink, NavSection, SidebarShell, SubNavLink } from './Sidebar'
import type { NavItem } from './Sidebar'

const overviewItems: NavItem[] = [
  { to: '/app', label: 'Dashboard', icon: LayoutDashboard, accent: 'primary', end: true },
  { to: '/app/findings', label: 'Findings', icon: ShieldAlert, accent: 'critical' },
]

// Operations pages are fixed product pages (not catalogue modules). Visibility per permission comes in Phase B/D.
const operationsItems: NavItem[] = [
  { to: '/app/ops/watch-list', label: 'Watch List', icon: ListChecks, accent: 'cyan' },
  { to: '/app/ops/users', label: 'Users', icon: Users, accent: 'emerald' },
  { to: '/app/ops/reports', label: 'Reports', icon: FileText, accent: 'violet' },
  { to: '/app/ops/takedowns', label: 'Takedown Requests', icon: Gavel, accent: 'primary' },
  {
    to: '/app/ops/power-of-attorney',
    label: 'Power of Attorney',
    icon: FileSignature,
    accent: 'high',
  },
  { to: '/app/ops/audit-log', label: 'Audit Log', icon: ScrollText, accent: 'amber' },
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

/** Organisation workspace layout (SRS 5, FR-UI-04/05). The module menu is built from the API registry. */
export function WorkspaceLayout() {
  const { data: modules, isPending, error } = useModuleRegistry()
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
    <div className="flex h-screen overflow-hidden">
      <SidebarShell tagline="Defender" footer="SolvoSky Defender EASM · authorised use only">
        <NavSection title="Overview">
          {overviewItems.map((item) => (
            <NavItemLink key={item.to} item={item} />
          ))}
        </NavSection>

        <NavSection title="Security modules">
          {isPending && (
            <li>
              <LoadingState label="Loading modules…" />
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
          {operationsItems.map((item) => (
            <NavItemLink key={item.to} item={item} />
          ))}
        </NavSection>
      </SidebarShell>

      <div className="flex min-w-0 flex-1 flex-col">
        <AppHeader context="Organisation workspace" status="Real-time monitoring" />
        <main className="min-w-0 flex-1 overflow-y-auto px-6 py-5">
          <Outlet />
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
        <SubNavLink to={`/app/m/${module.routeKey}`} label="Overview" accent={accent} />
      ) : (
        module.subModules.map((sub) => (
          <SubNavLink
            key={sub.code}
            to={`/app/m/${module.routeKey}/${sub.routeKey}`}
            label={sub.name}
            badge={statusBadge(sub.status)}
            accent={accent}
          />
        ))
      )}
    </NavGroup>
  )
}
