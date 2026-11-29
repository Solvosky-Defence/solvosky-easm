import { Outlet } from 'react-router'
import { LogoMark, LogoWordmark } from '../components/ui/Logo'
import { ThemeToggle } from './ThemeToggle'

/** Sign-in, first-login, forgot/reset password pages (Phase B). */
export function AuthLayout() {
  return (
    <div className="relative flex min-h-screen items-center justify-center bg-background px-4">
      <div
        className="pointer-events-none absolute inset-0 bg-[radial-gradient(ellipse_at_top,color-mix(in_oklab,var(--primary)_14%,transparent),transparent_60%)]"
        aria-hidden="true"
      />
      <div className="absolute right-4 top-4">
        <ThemeToggle />
      </div>
      <div className="panel relative w-full max-w-sm p-8">
        <div className="mb-6 flex items-center gap-2.5">
          <LogoMark />
          <LogoWordmark />
        </div>
        <Outlet />
      </div>
    </div>
  )
}
