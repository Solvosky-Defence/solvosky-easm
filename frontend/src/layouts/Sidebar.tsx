import { ChevronDown, ChevronsLeft, ChevronsRight } from 'lucide-react'
import type { LucideIcon } from 'lucide-react'
import { createContext, useContext, useEffect, useState } from 'react'
import type { ReactNode } from 'react'
import { NavLink } from 'react-router'
import { LogoMark, LogoWordmark } from '../components/ui/Logo'
import { accentClasses } from '../config/module-icons'
import type { Accent } from '../config/module-icons'
import { cn } from '../lib/cn'

export interface NavItem {
  to: string
  label: string
  icon: LucideIcon
  accent?: Accent
  badge?: string
  end?: boolean
}

interface SidebarState {
  collapsed: boolean
  expand: () => void
}

const SidebarContext = createContext<SidebarState>({ collapsed: false, expand: () => undefined })

const COLLAPSED_KEY = 'solvosky-easm-sidebar-collapsed'

function readCollapsed(): boolean {
  try {
    return window.localStorage.getItem(COLLAPSED_KEY) === '1'
  } catch {
    return false
  }
}

export function SidebarShell({
  tagline,
  children,
  footer,
}: {
  tagline?: string
  children: ReactNode
  footer?: ReactNode
}) {
  const [collapsed, setCollapsed] = useState<boolean>(readCollapsed)

  useEffect(() => {
    try {
      window.localStorage.setItem(COLLAPSED_KEY, collapsed ? '1' : '0')
    } catch {
      // Storage unavailable – the choice lasts for this session only.
    }
  }, [collapsed])

  const ToggleIcon = collapsed ? ChevronsRight : ChevronsLeft

  return (
    <SidebarContext.Provider value={{ collapsed, expand: () => setCollapsed(false) }}>
      <aside
        className={cn(
          'flex h-screen shrink-0 flex-col border-r border-sidebar-border bg-sidebar transition-[width] duration-200',
          collapsed ? 'w-[68px]' : 'w-[258px]',
        )}
      >
        <div
          className={cn(
            'flex h-[61px] shrink-0 items-center gap-2.5 border-b border-sidebar-border',
            collapsed ? 'justify-center px-2' : 'px-4',
          )}
        >
          <LogoMark className="shrink-0" />
          {!collapsed && <LogoWordmark tagline={tagline} />}
        </div>

        <nav
          aria-label="Main navigation"
          className={cn('flex-1 space-y-4 overflow-y-auto py-4', collapsed ? 'px-2' : 'px-3')}
        >
          {children}
        </nav>

        <div className="space-y-2 border-t border-sidebar-border p-3">
          {!collapsed && footer && (
            <div className="px-1 text-[10px] text-muted-foreground/70">{footer}</div>
          )}
          <button
            type="button"
            onClick={() => setCollapsed((value) => !value)}
            className="flex w-full items-center justify-center gap-2 rounded-lg px-2 py-1.5 text-xs text-muted-foreground hover:bg-sidebar-accent/60 hover:text-foreground"
            aria-label={collapsed ? 'Expand sidebar' : 'Collapse sidebar'}
            aria-expanded={!collapsed}
          >
            <ToggleIcon className="size-4" aria-hidden="true" />
            {!collapsed && <span>Collapse</span>}
          </button>
        </div>
      </aside>
    </SidebarContext.Provider>
  )
}

export function NavSection({ title, children }: { title: string; children: ReactNode }) {
  const { collapsed } = useContext(SidebarContext)
  return (
    <div>
      {collapsed ? (
        <div className="mx-3 mb-2 border-t border-sidebar-border" aria-hidden="true" />
      ) : (
        <p className="px-2 pb-1.5 text-[10px] font-semibold uppercase tracking-[0.16em] text-muted-foreground/70">
          {title}
        </p>
      )}
      <ul className="space-y-0.5" aria-label={collapsed ? title : undefined}>
        {children}
      </ul>
    </div>
  )
}

function SmallBadge({ children }: { children: ReactNode }) {
  return (
    <span className="rounded border border-sidebar-border px-1 py-px text-[9px] font-semibold uppercase tracking-wider text-muted-foreground">
      {children}
    </span>
  )
}

const itemBase =
  'grid items-center gap-2.5 rounded-lg px-2 py-2 text-sm transition-colors outline-none'

export function NavItemLink({ item }: { item: NavItem }) {
  const { collapsed } = useContext(SidebarContext)
  const Icon = item.icon
  const accent = accentClasses[item.accent ?? 'primary']

  return (
    <li>
      <NavLink
        to={item.to}
        end={item.end}
        title={collapsed ? item.label : undefined}
        aria-label={collapsed ? item.label : undefined}
        className={({ isActive }) =>
          cn(
            itemBase,
            collapsed ? 'grid-cols-1 justify-items-center' : 'grid-cols-[auto_minmax(0,1fr)_auto]',
            isActive
              ? cn('bg-sidebar-accent font-medium text-foreground', accent.bar)
              : 'text-sidebar-foreground/80 hover:bg-sidebar-accent/60 hover:text-foreground',
          )
        }
      >
        <Icon className={cn('size-4 shrink-0', accent.text)} aria-hidden="true" />
        {!collapsed && <span className="truncate">{item.label}</span>}
        {!collapsed && (item.badge ? <SmallBadge>{item.badge}</SmallBadge> : <span />)}
      </NavLink>
    </li>
  )
}

/** A module with sub-pages. Controlled by the layout so only one module is open at a time. */
export function NavGroup({
  label,
  icon: Icon,
  accent = 'primary',
  badge,
  open,
  active,
  onToggle,
  children,
}: {
  label: string
  icon: LucideIcon
  accent?: Accent
  badge?: string
  open: boolean
  /** The current page belongs to this module. */
  active: boolean
  onToggle: () => void
  children: ReactNode
}) {
  const { collapsed, expand } = useContext(SidebarContext)
  const colors = accentClasses[accent]

  return (
    <li>
      <button
        type="button"
        onClick={() => {
          if (collapsed) {
            expand()
            if (!open) onToggle()
            return
          }
          onToggle()
        }}
        aria-expanded={collapsed ? undefined : open}
        title={collapsed ? label : undefined}
        aria-label={collapsed ? label : undefined}
        className={cn(
          itemBase,
          'w-full text-left',
          collapsed
            ? 'grid-cols-1 justify-items-center'
            : 'grid-cols-[auto_minmax(0,1fr)_auto_auto]',
          active
            ? cn('bg-sidebar-accent font-medium text-foreground', colors.bar)
            : 'text-sidebar-foreground/80 hover:bg-sidebar-accent/60 hover:text-foreground',
        )}
      >
        <Icon className={cn('size-4 shrink-0', colors.text)} aria-hidden="true" />
        {!collapsed && (
          <>
            <span className="truncate">{label}</span>
            {badge ? <SmallBadge>{badge}</SmallBadge> : <span />}
            <ChevronDown
              className={cn(
                'size-3.5 shrink-0 text-muted-foreground transition-transform',
                open && 'rotate-180',
              )}
              aria-hidden="true"
            />
          </>
        )}
      </button>
      {open && !collapsed && (
        <ul className="ml-4 mt-0.5 space-y-0.5 border-l border-sidebar-border pl-3">{children}</ul>
      )}
    </li>
  )
}

export function SubNavLink({
  to,
  label,
  badge,
  accent = 'primary',
}: {
  to: string
  label: string
  badge?: string
  accent?: Accent
}) {
  const colors = accentClasses[accent]
  return (
    <li>
      <NavLink
        to={to}
        end
        className={({ isActive }) =>
          cn(
            'flex items-center gap-2 rounded-md px-2 py-1.5 text-[13px] transition-colors',
            isActive
              ? cn('bg-primary/12 font-medium', colors.text)
              : 'text-sidebar-foreground/70 hover:bg-sidebar-accent/60 hover:text-foreground',
          )
        }
      >
        <span className="truncate">{label}</span>
        {badge && (
          <span className="ml-auto">
            <SmallBadge>{badge}</SmallBadge>
          </span>
        )}
      </NavLink>
    </li>
  )
}
