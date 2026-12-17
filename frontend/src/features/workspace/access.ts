import type { Me } from './api'

/** Permission codes the UI checks (same codes as the API's catalogue). */
export const PERMISSIONS = {
  watchListView: 'watchlist.view',
  usersAnalystCreate: 'users.analyst.create',
  usersManage: 'users.manage',
  reportsGenerate: 'reports.generate',
  takedownsCreate: 'takedowns.create',
  poaUpload: 'poa.upload',
  auditView: 'audit.view',
  findingsView: 'findings.view',
  findingsStatusChange: 'findings.status.change',
  findingsComment: 'findings.comment',
  findingsAssign: 'findings.assign',
  findingsSensitiveReveal: 'findings.sensitive.reveal',
} as const

export type Permission = (typeof PERMISSIONS)[keyof typeof PERMISSIONS]

/** True when the signed-in user holds the permission. Unknown user (still loading) = not allowed. */
export function can(me: Me | undefined, permission: string): boolean {
  return me?.permissions.includes(permission) ?? false
}

/** Whether a module (by catalogue code) is part of the organisation's subscription. */
export function hasModule(me: Me | undefined, moduleCode: string): boolean {
  return me?.modules.includes(moduleCode) ?? false
}

/** Keeps the items whose permission the user holds; items without one are always shown. */
export function allowedItems<T extends { permission?: string }>(
  items: T[],
  me: Me | undefined,
): T[] {
  return items.filter((item) => !item.permission || can(me, item.permission))
}

const SUBSCRIPTION_LABELS: Record<string, string> = {
  Trial: 'Free trial',
  Active: 'Real-time monitoring',
  Paused: 'Monitoring paused',
  Expired: 'Subscription expired',
  Cancelled: 'Subscription cancelled',
}

/** Small line under the organisation name in the header. */
export function organisationStatus(me: Me | undefined): string | undefined {
  const organization = me?.organization
  if (!organization) return undefined
  const status =
    SUBSCRIPTION_LABELS[organization.subscriptionStatus] ?? organization.subscriptionStatus
  return organization.rootDomain ? `${organization.rootDomain} · ${status}` : status
}
