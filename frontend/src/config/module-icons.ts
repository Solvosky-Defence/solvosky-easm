import {
  AppWindow,
  AtSign,
  BadgeCheck,
  BrickWall,
  Bug,
  Building2,
  CodeXml,
  Copy,
  CreditCard,
  Eye,
  FileBadge,
  FileSearch,
  Gauge,
  Globe,
  HeartPulse,
  SlidersHorizontal,
  History,
  IdCard,
  Image,
  KeyRound,
  Layers,
  LockKeyhole,
  MailCheck,
  MailX,
  MapPin,
  Network,
  Package,
  Plug,
  Radar,
  Router,
  Rss,
  ScanEye,
  ScanSearch,
  Server,
  Skull,
  Smartphone,
  TriangleAlert,
  Truck,
  Unlink,
  UserX,
  Users,
} from 'lucide-react'
import type { LucideIcon } from 'lucide-react'

/**
 * The only module data the frontend owns: icon key → icon and accent colour (ADR 0002, foundation 15).
 * Names, order and status come from the API. Unknown keys fall back to a neutral icon and the primary accent.
 * Every module has its own icon (none repeats a menu icon such as Findings), so the collapsed menu stays readable.
 */
const moduleIcons: Record<string, LucideIcon> = {
  brandguard: BadgeCheck,
  assetscope: Radar,
  mailshield: MailCheck,
  infrasight: Server,
  surfacewatch: ScanSearch,
  reputrac: Gauge,
  vulnintel: Bug,
  darkweb: Skull,
  threatintel: ScanEye,
  supplychain: Truck,
}

export function moduleIcon(iconKey: string): LucideIcon {
  return moduleIcons[iconKey] ?? Layers
}

/** Icon of each sub-module (by sub-module code), shown next to its name in the menu. */
const subModuleIcons: Record<string, LucideIcon> = {
  // Brand Defense
  'social-presence': Users,
  'rogue-app-detection': Smartphone,
  'domain-impersonation': Copy,
  'fake-website-detection': AppWindow,
  'code-exposure': CodeXml,
  'brand-visibility': Eye,
  'brandmention-radar': AtSign,
  // Asset Radar
  'subdomain-mapper': Network,
  'whois-watchguard': FileSearch,
  'ip-discovery': MapPin,
  // Mail Defense
  'email-spoofing': MailX,
  'mail-security': LockKeyhole,
  'bimi-records': Image,
  // Asset Radar (formerly InfraSight)
  'tech-stack': Layers,
  'historic-ip': History,
  // Surface Intelligence
  'open-ports': Plug,
  'subdomain-takeover': Unlink,
  'header-health': HeartPulse,
  certpulse: FileBadge,
  waflyzer: BrickWall,
  // Threat Reputation
  'ip-reputation': Router,
  'domain-reputation': Globe,
  // Vulnerability Radar (Admin Exposure is in Surface Intelligence)
  vulnerabilities: TriangleAlert,
  'library-scanner': Package,
  'admin-portal': KeyRound,
  'app-misconfig': SlidersHorizontal,
  // Dark Web
  'card-leak': CreditCard,
  'customer-leaks': UserX,
  'employee-leaks': IdCard,
  'third-party-leaks': Building2,
  // Threat Intelligence
  'threat-feed': Rss,
}

/** The sub-module's icon; null for an unknown code (the menu then shows the name only). */
export function subModuleIcon(code: string): LucideIcon | null {
  return subModuleIcons[code] ?? null
}

export type Accent =
  'primary' | 'cyan' | 'violet' | 'emerald' | 'amber' | 'critical' | 'high' | 'info' | 'muted'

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
  info: { text: 'text-info', soft: 'bg-info/12', bar: 'shadow-[inset_2px_0_0_0_var(--info)]' },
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
  infrasight: 'info',
  surfacewatch: 'high',
  vulnintel: 'critical',
  darkweb: 'violet',
  threatintel: 'primary',
  supplychain: 'emerald',
}

export function moduleAccent(iconKey: string): Accent {
  return moduleAccents[iconKey] ?? 'primary'
}
