import { useParams } from 'react-router'
import { EmptyState } from '../../components/feedback/States'
import { PageHeader, PlannedPanel } from '../PageHeader'

const operationsPages: Record<string, { title: string; phase: string; summary: string }> = {
  'watch-list': {
    title: 'Watch List',
    phase: 'Phase D',
    summary:
      'Monitored identifiers and their verification status (read-only for organisation users).',
  },
  users: {
    title: 'Users',
    phase: 'Phase D',
    summary: 'Invite and manage Security Analysts of your organisation.',
  },
  reports: {
    title: 'Reports',
    phase: 'Phase H',
    summary: 'Executive and technical PDF/CSV reports, history and schedules.',
  },
  takedowns: {
    title: 'Takedown Requests',
    phase: 'Phase H',
    summary: 'Request removal of impersonating websites, apps and profiles.',
  },
  'power-of-attorney': {
    title: 'Power of Attorney',
    phase: 'Phase H',
    summary: 'Upload and track the Power of Attorney needed for takedowns.',
  },
  'audit-log': {
    title: 'Audit Log',
    phase: 'Phase D',
    summary: 'Tamper-evident record of every security-relevant action in your organisation.',
  },
  settings: {
    title: 'Settings',
    phase: 'Phase D',
    summary: 'Profile, password, MFA, sessions, notifications and integrations.',
  },
}

export function OperationsPage() {
  const { pageKey } = useParams()
  const page = pageKey ? operationsPages[pageKey] : undefined

  if (!page) {
    return <EmptyState title="Page not found" />
  }

  return (
    <>
      <PageHeader title={page.title} />
      <PlannedPanel phase={page.phase}>{page.summary}</PlannedPanel>
    </>
  )
}

export function FindingsPage() {
  return (
    <>
      <PageHeader
        title="Findings"
        description="Unified triage queue for findings from all modules."
      />
      <PlannedPanel phase="Phase F">
        Search, filters, sorting, export, investigation drawer and assignment (SRS 5.6).
      </PlannedPanel>
    </>
  )
}
