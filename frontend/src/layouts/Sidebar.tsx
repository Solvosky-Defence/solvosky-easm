import { ChevronDown, ChevronsLeft } from 'lucide-react'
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

  // Open: the « button collapses the menu. Collapsed: the logo itself opens it again (no extra button at the bottom).
  const collapseButton = (
    <button
      type="button"
      onClick={() => setCollapsed(true)}
      className="grid size-9 shrink-0 place-items-center rounded-full border border-sidebar-border text-muted-foreground transition duration-150 hover:border-primary/40 hover:bg-sidebar-accent hover:text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40"
      aria-label="Collapse sidebar"
      title="Collapse sidebar"
      aria-expanded
    >
      <ChevronsLeft className="size-4" aria-hidden="true" />
    </button>
  )

  return (
    <SidebarContext.Provider value={{ collapsed, expand: () => setCollapsed(false) }}>
      <aside
        className={cn(
          'flex h-full shrink-0 flex-col overflow-hidden rounded-3xl border border-sidebar-border bg-sidebar shadow-[0_18px_40px_-28px_rgb(0_0_0/0.45)] transition-[width] duration-200',
          collapsed ? 'w-[72px]' : 'w-[288px]',
        )}
      >
        <div
          className={cn(
            'flex h-[68px] shrink-0 items-center gap-2.5',
            collapsed ? 'justify-center px-2' : 'justify-between pl-5 pr-4',
          )}
        >
          {collapsed ? (
            <button
              type="button"
              onClick={() => setCollapsed(false)}
              className="grid place-items-center rounded-xl p-1 transition duration-150 hover:bg-sidebar-accent focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40"
              aria-label="Expand sidebar"
              title="Expand sidebar"
              aria-expanded={false}
            >
              <LogoMark className="shrink-0" />
            </button>
          ) : (
            <>
              <span className="flex min-w-0 items-center gap-2.5">
                <LogoMark className="shrink-0" />
                <LogoWordmark tagline={tagline} />
              </span>
              {collapseButton}
            </>
          )}
        </div>

        <nav
          aria-label="Main navigation"
          className={cn('flex-1 space-y-5 overflow-y-auto pb-4 pt-2', collapsed ? 'px-2' : 'px-3')}
        >
          {children}
        </nav>

        {!collapsed && footer && (
          <div className="border-t border-sidebar-border px-5 py-3 text-[10.5px] text-muted-foreground/70">
            {footer}
          </div>
        )}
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
        <p className="px-3 pb-2 text-[11.5px] font-semibold uppercase tracking-[0.12em] text-muted-foreground">
          {title}
        </p>
      )}
      <ul className="space-y-1" aria-label={collapsed ? title : undefined}>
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

/**
 * Menu names are always shown in full: a long module or sub-module name wraps onto a second line instead of being
 * cut off with "…" (names come from the catalogue and can be long, e.g. "Vulnerability Radar").
 */
const navLabel = 'min-w-0 break-words leading-snug'

const itemBase =
  'group/nav grid items-center gap-3 rounded-xl px-2.5 py-1.5 text-[14.5px] font-medium outline-none transition-colors duration-150 focus-visible:ring-2 focus-visible:ring-primary/40'

/**
 * Coloured icon tile: each module / page keeps its own theme colour (soft tint + coloured icon); the tile grows a
 * little on hover and gets a ring when its page is open.
 */
function IconTile({
  icon: Icon,
  accent,
  active,
}: {
  icon: LucideIcon
  accent: Accent
  active: boolean
}) {
  const colors = accentClasses[accent]
  return (
    <span
      className={cn(
        'grid size-8 shrink-0 place-items-center rounded-lg transition duration-150 group-hover/nav:scale-105',
        colors.soft,
        colors.text,
        active && 'shadow-sm ring-1 ring-current/30',
      )}
    >
      <Icon className="size-[17px]" aria-hidden="true" />
    </span>
  )
}

export function NavItemLink({ item }: { item: NavItem }) {
  const { collapsed } = useContext(SidebarContext)
  const Icon = item.icon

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
            collapsed
              ? 'grid-cols-1 justify-items-center px-2'
              : 'grid-cols-[auto_minmax(0,1fr)_auto]',
            isActive
              ? 'bg-sidebar-accent font-semibold text-foreground'
              : 'text-sidebar-foreground/85 hover:bg-sidebar-accent hover:text-foreground',
          )
        }
      >
        {({ isActive }) => (
          <>
            <IconTile icon={Icon} accent={item.accent ?? 'primary'} active={isActive} />
            {!collapsed && <span className={navLabel}>{item.label}</span>}
            {!collapsed && (item.badge ? <SmallBadge>{item.badge}</SmallBadge> : <span />)}
          </>
        )}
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
  /** The module's theme colour (icon tile and its sub-pages). */
  accent?: Accent
  badge?: string
  open: boolean
  /** The current page belongs to this module. */
  active: boolean
  onToggle: () => void
  children: ReactNode
}) {
  const { collapsed, expand } = useContext(SidebarContext)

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
            ? 'grid-cols-1 justify-items-center px-2'
            : 'grid-cols-[auto_minmax(0,1fr)_auto_auto]',
          active
            ? cn('text-foreground', collapsed && 'bg-sidebar-accent')
            : 'text-sidebar-foreground/85 hover:bg-sidebar-accent hover:text-foreground',
        )}
      >
        <IconTile icon={Icon} accent={accent} active={active} />
        {!collapsed && (
          <>
            <span className={cn(navLabel, active && 'font-semibold')}>{label}</span>
            {badge ? <SmallBadge>{badge}</SmallBadge> : <span />}
            <ChevronDown
              className={cn(
                'size-4 shrink-0 text-muted-foreground transition-transform duration-200',
                open && 'rotate-180 text-foreground',
              )}
              aria-hidden="true"
            />
          </>
        )}
      </button>
      {open && !collapsed && <ul className="nav-tree panel-in ml-[25px] mt-1">{children}</ul>}
    </li>
  )
}

/** A sub-page of a module, drawn on the tree line under its module. */
export function SubNavLink({
  to,
  label,
  badge,
  icon: Icon,
  accent = 'primary',
}: {
  to: string
  label: string
  badge?: string
  icon?: LucideIcon | null
  /** The module's theme colour: the icon is drawn in it, the open page gets its tint. */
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
            'group/sub flex items-center gap-2.5 rounded-xl px-3.5 py-2.5 text-[14px] transition-colors duration-150 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40',
            isActive
              ? cn('font-semibold', colors.soft, colors.text)
              : 'text-sidebar-foreground/75 hover:bg-sidebar-accent hover:text-foreground',
          )
        }
      >
        {({ isActive }) => (
          <>
            {Icon && (
              <Icon
                className={cn(
                  'size-4 shrink-0 transition duration-150',
                  colors.text,
                  isActive ? 'opacity-100' : 'opacity-70 group-hover/sub:opacity-100',
                )}
                aria-hidden="true"
              />
            )}
            <span className={cn(navLabel, 'min-w-0 flex-1')}>{label}</span>
            {badge && (
              <span className="ml-auto">
                <SmallBadge>{badge}</SmallBadge>
              </span>
            )}
          </>
        )}
      </NavLink>
    </li>
  )
}
