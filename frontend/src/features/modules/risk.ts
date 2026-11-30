import type { ResultRow } from './types'

export type RiskLevel = 'critical' | 'high' | 'medium' | 'low'

export const riskStyles: Record<RiskLevel, string> = {
  critical: 'border-critical/40 bg-critical/12 text-critical',
  high: 'border-high/40 bg-high/12 text-high',
  medium: 'border-medium/40 bg-medium/12 text-medium',
  low: 'border-low/40 bg-low/12 text-low',
}

/**
 * Module risk badge ("HIGH RISK"): the highest severity among results that are still Open.
 * None when nothing is open (informational results never raise the badge).
 */
export function moduleRisk(rows: ResultRow[]): RiskLevel | undefined {
  const open = new Set(rows.filter((r) => r.status === 'Open').map((r) => r.severity))
  return (['critical', 'high', 'medium', 'low'] as const).find((level) => open.has(level))
}
