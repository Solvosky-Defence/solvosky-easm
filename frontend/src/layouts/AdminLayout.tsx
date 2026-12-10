import {
  Activity,
  Building2,
  CreditCard,
  Fingerprint,
  Gavel,
  LayoutDashboard,
  ScanLine,
  ShieldHalf,
  SlidersHorizontal,
  Users,
} from 'lucide-react'
import { Outlet } from 'react-router'
import { useMe } from '../features/workspace/api'
import { DEFAULT_TIME_ZONE } from '../lib/datetime'
import { AppHeader } from './AppHeader'
import { NavItemLink, NavSection, SidebarShell } from './Sidebar'
import type { NavItem } from './Sidebar'

// Super Admin Panel navigation (SRS 4). RequireSession guards the route; the API enforces access regardless.
const adminSections: { title: string; items: NavItem[] }[] = [
  {
    title: 'Overview',
    items: [
      { to: '/admin', label: 'Overview', icon: LayoutDashboard, accent: 'primary', end: true },
    ],
  },
  {
    title: 'Tenants',
    items: [
      { to: '/admin/organizations', label: 'Organizations', icon: Building2, accent: 'cyan' },
      { to: '/admin/users', label: 'Users', icon: Users, accent: 'emerald' },
      { to: '/admin/identifiers', label: 'Identifiers', icon: Fingerprint, accent: 'violet' },
    ],
  },
  {
    title: 'Billing',
    items: [
      { to: '/admin/subscriptions', label: 'Subscriptions', icon: CreditCard, accent: 'amber' },
    ],
  },
  {
    title: 'Operations',
    items: [
      { to: '/admin/takedowns', label: 'Takedowns', icon: Gavel, accent: 'high' },
      { to: '/admin/activity', label: 'Activity', icon: Activity, accent: 'cyan' },
      { to: '/admin/scans', label: 'Scans & costs', icon: ScanLine, accent: 'critical' },
    ],
  },
  {
    title: 'Platform',
    items: [
      {
        to: '/admin/settings',
        label: 'Platform settings',
        icon: SlidersHorizontal,
        accent: 'muted',
      },
    ],
  },
]

export function AdminLayout() {
  const { data: me } = useMe()

  return (
    <div className="flex h-screen gap-3 overflow-hidden bg-background p-3">
      <SidebarShell tagline="Super Admin" footer="Platform administration · all actions audited">
        {adminSections.map((section) => (
          <NavSection key={section.title} title={section.title}>
            {section.items.map((item) => (
              <NavItemLink key={item.to} item={item} />
            ))}
          </NavSection>
        ))}
      </SidebarShell>

      <div className="app-canvas flex min-w-0 flex-1 flex-col overflow-hidden rounded-3xl border border-border bg-card shadow-[0_18px_40px_-28px_rgb(0_0_0/0.45)]">
        <AppHeader
          context="Super Admin Panel"
          contextIcon={<ShieldHalf className="size-4" aria-hidden="true" />}
          status="All organisations"
        />
        <main className="min-w-0 flex-1 overflow-y-auto px-6 py-6 xl:px-8">
          {/* Drawn again when the display time zone changes, so no table keeps times in the old zone. */}
          <Outlet key={me?.timeZone ?? DEFAULT_TIME_ZONE} />
        </main>
      </div>
    </div>
  )
}
