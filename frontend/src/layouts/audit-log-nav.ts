import { ShieldCheck, UserRound } from 'lucide-react'

/** Audit Log has two pages: what admins did, and what Analysts did. */
export const AUDIT_LOG_PAGES = [
  { to: '/app/ops/audit-log/admin', label: 'Admin Activity', icon: ShieldCheck },
  { to: '/app/ops/audit-log/users', label: 'User Activity', icon: UserRound },
] as const

export function isAuditLogPath(pathname: string): boolean {
  return pathname === '/app/ops/audit-log' || pathname.startsWith('/app/ops/audit-log/')
}
