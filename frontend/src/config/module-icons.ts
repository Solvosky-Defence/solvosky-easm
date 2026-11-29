import {
  Bug,
  Globe,
  Layers,
  Mail,
  Network,
  Radar,
  ScanEye,
  Server,
  ShieldAlert,
  Skull,
  Truck,
} from 'lucide-react'
import type { LucideIcon } from 'lucide-react'

/**
 * The only module data the frontend owns: icon key → icon and accent colour (ADR 0002, foundation 15).
 * Names, order and status come from the API. Unknown keys fall back to a neutral icon and the primary accent.
 */
const moduleIcons: Record<string, LucideIcon> = {
  assetscope: Radar,
  surfacewatch: Network,
  mailshield: Mail,
  infrasight: Server,
  vulnintel: Bug,
  reputrac: Globe,
  brandguard: ShieldAlert,
  darkweb: Skull,
  threatintel: ScanEye,
  supplychain: Truck,
}

export function moduleIcon(iconKey: string): LucideIcon {
  return moduleIcons[iconKey] ?? Layers
}

export type Accent =
  'primary' | 'cyan' | 'violet' | 'emerald' | 'amber' | 'critical' | 'high' | 'muted'

/** Full class names (Tailwind only generates classes it can see written out). */
export interface AccentClasses {
  text: string
  /** Soft tinted background for icon tiles and active sub-links. */
  soft: string
  /** Left accent bar on the active sidebar item. */
  bar: string
}

export const accentClasses: Record<Accent, AccentClasses> = {
  primary: {
    text: 'text-primary',
    soft: 'bg-primary/12',
    bar: 'shadow-[inset_2px_0_0_0_var(--primary)]',
  },
  cyan: { text: 'text-cyan', soft: 'bg-cyan/12', bar: 'shadow-[inset_2px_0_0_0_var(--cyan)]' },
  violet: {
    text: 'text-violet',
    soft: 'bg-violet/12',
    bar: 'shadow-[inset_2px_0_0_0_var(--violet)]',
  },
  emerald: {
    text: 'text-emerald',
    soft: 'bg-emerald/12',
    bar: 'shadow-[inset_2px_0_0_0_var(--emerald)]',
  },
  amber: { text: 'text-amber', soft: 'bg-amber/12', bar: 'shadow-[inset_2px_0_0_0_var(--amber)]' },
  critical: {
    text: 'text-critical',
    soft: 'bg-critical/12',
    bar: 'shadow-[inset_2px_0_0_0_var(--critical)]',
  },
  high: { text: 'text-high', soft: 'bg-high/12', bar: 'shadow-[inset_2px_0_0_0_var(--high)]' },
  muted: {
    text: 'text-muted-foreground',
    soft: 'bg-muted',
    bar: 'shadow-[inset_2px_0_0_0_var(--muted-foreground)]',
  },
}

const moduleAccents: Record<string, Accent> = {
  brandguard: 'violet',
  assetscope: 'cyan',
  mailshield: 'amber',
  reputrac: 'emerald',
  infrasight: 'primary',
  surfacewatch: 'high',
  vulnintel: 'critical',
  darkweb: 'violet',
  threatintel: 'primary',
  supplychain: 'emerald',
}

export function moduleAccent(iconKey: string): Accent {
  return moduleAccents[iconKey] ?? 'primary'
}
