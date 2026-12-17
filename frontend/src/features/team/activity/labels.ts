/** Words for the activity log: action codes, action types (categories) and resource types. */

const ACTION_LABELS: Record<string, string> = {
  'auth.signed-in': 'Signed in',
  'page.viewed': 'Page viewed',
  'ui.clicked': 'Clicked',
  'report.exported': 'Exported',
  'user.invited': 'User invited',
  'user.updated': 'User updated',
  'user.suspended': 'User suspended',
  'user.reactivated': 'User reactivated',
  'user.invitation-resent': 'Invitation resent',
  'user.password-reset-requested': 'Password reset requested',
  'user.password-reset': 'Password reset',
  'user.mfa-email-code-requested': 'Authenticator recovery requested',
  'user.mfa-self-reset': 'Authenticator reset',
  'finding.assigned': 'Finding assigned',
  'finding.status-changed': 'Finding status changed',
  'finding.commented': 'Finding commented',
  'identifier.added': 'Identifier added',
  'identifier.verified': 'Identifier verified',
  'identifier.rejected': 'Identifier rejected',
  'identifier.removed': 'Identifier removed',
  'identifier.removed-with-data': 'Identifier removed with data',
  'takedown.filed': 'Takedown requested',
  'takedown.updated': 'Takedown updated',
}

/** "Finding assigned" for finding.assigned; unknown codes in plain words ("user.something-new" → "Something new"). */
export function actionLabel(action: string): string {
  const known = ACTION_LABELS[action]
  if (known) return known
  const words = action
    .replace(/^[a-z]+\./, '')
    .replace(/[._-]+/g, ' ')
    .trim()
  return words ? words[0]!.toUpperCase() + words.slice(1) : action
}

export const CATEGORY_LABELS: Record<string, string> = {
  auth: 'Sign-ins',
  user: 'Users',
  finding: 'Findings',
  identifier: 'Identifiers',
  takedown: 'Takedowns',
  report: 'Exports',
  page: 'Page views',
  ui: 'Clicks',
}

export const RESOURCE_LABELS: Record<string, string> = {
  user: 'User',
  finding: 'Finding',
  identifier: 'Identifier',
  takedown: 'Takedown',
  report: 'Report',
  page: 'Page',
}

export const labelOf = (labels: Record<string, string>, code: string | null | undefined) =>
  code ? (labels[code] ?? code) : '—'

/** Badge colour per action type (theme tokens; the label always carries the meaning too). */
export const CATEGORY_TONE: Record<string, string> = {
  auth: 'border-cyan/40 bg-cyan/10 text-cyan',
  user: 'border-violet/40 bg-violet/10 text-violet',
  finding: 'border-high/40 bg-high/10 text-high',
  identifier: 'border-emerald/40 bg-emerald/10 text-emerald',
  takedown: 'border-critical/40 bg-critical/10 text-critical',
  report: 'border-primary/40 bg-primary/10 text-primary',
  page: 'border-border bg-surface-2 text-muted-foreground',
  ui: 'border-amber/40 bg-amber/10 text-amber',
}
