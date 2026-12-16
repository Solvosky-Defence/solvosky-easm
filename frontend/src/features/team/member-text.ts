import type { UserRole } from '../admin/api'

/** Two letters for the avatar: first letters of the first and last word ("Ana Analyst" → "AA"). */
export function initials(name: string): string {
  const words = name.trim().split(/\s+/).filter(Boolean)
  if (words.length === 0) return '?'
  const first = words[0]![0] ?? ''
  const last = words.length > 1 ? (words.at(-1)![0] ?? '') : (words[0]![1] ?? '')
  return (first + last).toUpperCase()
}

/** Role chips of the Members tab. There are only two organisation roles (no Viewer role). */
export const ROLE_CHIPS: {
  value: '' | Extract<UserRole, 'OrgAdmin' | 'Analyst'>
  label: string
}[] = [
  { value: '', label: 'All roles' },
  { value: 'OrgAdmin', label: 'Org Admin' },
  { value: 'Analyst', label: 'Analyst' },
]

/** "Invited" etc. for the Activity tab, from the audit action code. */
const ACTION_LABELS: Record<string, string> = {
  'user.invited': 'Invited',
  'user.updated': 'Updated',
  'user.suspended': 'Suspended',
  'user.reactivated': 'Reactivated',
  'user.invitation-resent': 'Invitation resent',
  'user.password-reset-requested': 'Password reset requested',
  'user.mfa-email-code-requested': 'Authenticator recovery requested',
  'user.mfa-self-reset': 'Authenticator reset',
}

export function actionLabel(action: string): string {
  return ACTION_LABELS[action] ?? action.replace(/^user\./, '').replace(/[._-]/g, ' ')
}
