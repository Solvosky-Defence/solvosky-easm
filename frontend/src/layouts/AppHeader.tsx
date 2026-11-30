import { Bell, Building2, ChevronDown, LogOut, ShieldCheck } from 'lucide-react'
import { useState } from 'react'
import type { ReactNode } from 'react'
import { useAuth } from '../features/auth/auth-context'
import type { UserRole } from '../features/auth/api'
import { ThemeToggle } from './ThemeToggle'

/**
 * Top bar shared by the workspace and the admin panel.
 * The signed-in user and Sign out are live; the organisation switcher (B8) and notifications (Phase D)
 * still show neutral placeholders and are disabled (no fake data).
 */
export function AppHeader({
  context,
  contextIcon,
  status,
}: {
  /** Organisation name (workspace) or panel name (admin). */
  context: string
  contextIcon?: ReactNode
  /** Small line under the name, for example "Real-time monitoring". */
  status?: string
}) {
  return (
    <header className="sticky top-0 z-30 grid h-[61px] shrink-0 grid-cols-[minmax(0,1fr)_auto] items-center gap-3 border-b border-border bg-background/85 px-4 backdrop-blur-xl">
      <div className="min-w-0">
        <button
          type="button"
          disabled
          title="Organisation switcher – available after sign-in (Phase B)"
          className="flex max-w-full items-center gap-2.5 rounded-lg border border-border bg-surface px-2.5 py-1.5 text-left disabled:cursor-default"
        >
          <span className="grid h-8 w-8 shrink-0 place-items-center rounded-md bg-primary/15 text-primary">
            {contextIcon ?? <Building2 className="size-4" aria-hidden="true" />}
          </span>
          <span className="min-w-0">
            <span className="block truncate text-[13px] font-semibold">{context}</span>
            {status && (
              <span className="flex items-center gap-1.5 text-[11px] text-muted-foreground">
                <span className="relative flex size-1.5">
                  <span className="absolute inline-flex size-full animate-ping rounded-full bg-emerald opacity-60 motion-reduce:animate-none" />
                  <span className="relative inline-flex size-1.5 rounded-full bg-emerald" />
                </span>
                {status}
              </span>
            )}
          </span>
          <ChevronDown className="size-3.5 shrink-0 text-muted-foreground" aria-hidden="true" />
        </button>
      </div>

      <div className="flex items-center gap-2">
        <button
          type="button"
          disabled
          aria-label="Notifications"
          title="Notifications – available in Phase D"
          className="grid h-9 w-9 place-items-center rounded-lg border border-border bg-surface text-muted-foreground disabled:cursor-default"
        >
          <Bell className="size-4" aria-hidden="true" />
        </button>
        <ThemeToggle />
        <UserMenu />
      </div>
    </header>
  )
}

const ROLE_LABELS: Record<UserRole, string> = {
  SuperAdmin: 'Super Admin',
  OrgAdmin: 'Organisation admin',
  Analyst: 'Analyst',
}

function UserMenu() {
  const { state, signOut } = useAuth()
  const [busy, setBusy] = useState(false)
  if (state.status !== 'signedIn') return null
  const { user } = state

  return (
    <div className="flex items-center gap-2">
      <div className="hidden items-center gap-2 rounded-lg border border-border bg-surface px-2 py-1.5 sm:flex">
        <span className="grid h-6 w-6 place-items-center rounded-full bg-primary/15 text-primary">
          <ShieldCheck className="size-3.5" aria-hidden="true" />
        </span>
        <span className="max-w-[180px] leading-tight">
          <span className="block truncate text-[12px] font-semibold" title={user.email}>
            {user.displayName || user.email}
          </span>
          <span className="block text-[10px] text-muted-foreground">
            {ROLE_LABELS[user.role] ?? user.role}
          </span>
        </span>
      </div>
      <button
        type="button"
        disabled={busy}
        onClick={() => {
          setBusy(true)
          void signOut().finally(() => setBusy(false))
        }}
        aria-label="Sign out"
        title="Sign out"
        className="grid h-9 w-9 place-items-center rounded-lg border border-border bg-surface text-muted-foreground hover:text-primary disabled:opacity-60"
      >
        <LogOut className="size-4" aria-hidden="true" />
      </button>
    </div>
  )
}
