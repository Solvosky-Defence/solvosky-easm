import type { FilterOption } from '../admin/AdminTable'
import type { ApiFindingStatus } from '../modules/findings-api'
import type { Assignee, QueueModule } from './api'

/** Query-string keys of the Findings page filters (kept in the URL). */
export const QUEUE_FILTER_KEYS = [
  'module',
  'subModule',
  'severity',
  'status',
  'assignee',
  'days',
  'sort',
] as const

export const SEVERITY_OPTIONS: FilterOption[] = ['Critical', 'High', 'Medium', 'Low']

export const STATUS_LABEL: Record<ApiFindingStatus, string> = {
  Open: 'Open',
  Fixed: 'Fixed',
  AcceptedRisk: 'Accept Risk',
  FalsePositive: 'False Positive',
}

export const STATUS_OPTIONS: FilterOption[] = (
  Object.entries(STATUS_LABEL) as [ApiFindingStatus, string][]
).map(([value, label]) => ({ value, label }))

export const DAY_OPTIONS: FilterOption[] = [
  { value: '1', label: 'Last 24 hours' },
  { value: '7', label: 'Last 7 days' },
  { value: '30', label: 'Last 30 days' },
  { value: '90', label: 'Last 90 days' },
]

/** Sort orders; the API default (no value) is Risk. */
export const SORT_OPTIONS: FilterOption[] = [
  { value: 'newest', label: 'Newest' },
  { value: 'severity', label: 'Severity' },
  { value: 'module', label: 'Module' },
  { value: 'lastSeen', label: 'Last seen' },
]

export const ASSIGNED_TO_ME = 'me'
export const UNASSIGNED = 'none'

/** Modules of the subscription, with their open findings. */
export function moduleOptions(modules: QueueModule[] | undefined): FilterOption[] {
  return (modules ?? []).map((m) => ({ value: m.code, label: `${m.name} (${m.open})` }))
}

/** Sub-modules of the chosen module (none until a module is chosen). */
export function subModuleOptions(
  modules: QueueModule[] | undefined,
  module: string | undefined,
): FilterOption[] {
  const found = module ? modules?.find((m) => m.code === module) : undefined
  return (found?.subModules ?? []).map((s) => ({ value: s.code, label: s.name }))
}

/** "Assigned to me", "Unassigned", then each person by name. */
export function assigneeOptions(people: Assignee[] | undefined): FilterOption[] {
  return [
    { value: ASSIGNED_TO_ME, label: 'Assigned to me' },
    { value: UNASSIGNED, label: 'Unassigned' },
    ...(people ?? []).map((p) => ({ value: p.id, label: p.name })),
  ]
}

export type RiskBand = 'critical' | 'high' | 'medium' | 'low' | 'none'

/** Colour band of a risk score (same cut-offs as the severities it is built from). */
export function riskBand(risk: number): RiskBand {
  if (risk >= 90) return 'critical'
  if (risk >= 70) return 'high'
  if (risk >= 45) return 'medium'
  if (risk > 0) return 'low'
  return 'none'
}
