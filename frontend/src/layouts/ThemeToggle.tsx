import { Monitor, Moon, Sun } from 'lucide-react'
import { useTheme } from '../app/theme/theme-context'
import type { ThemePreference } from '../app/theme/theme-context'

const order: ThemePreference[] = ['dark', 'light', 'system']
const labels: Record<ThemePreference, string> = {
  light: 'Light theme',
  dark: 'Dark theme',
  system: 'System theme',
}

export function ThemeToggle() {
  const { preference, setPreference } = useTheme()
  const next = order[(order.indexOf(preference) + 1) % order.length] ?? 'dark'
  const Icon = preference === 'light' ? Sun : preference === 'dark' ? Moon : Monitor

  return (
    <button
      type="button"
      onClick={() => setPreference(next)}
      aria-label={`${labels[preference]} – switch to ${labels[next].toLowerCase()}`}
      title={labels[preference]}
      className="grid h-9 w-9 place-items-center rounded-lg border border-border bg-surface text-muted-foreground transition-colors hover:bg-accent hover:text-foreground"
    >
      <Icon className="size-4" aria-hidden="true" />
    </button>
  )
}
