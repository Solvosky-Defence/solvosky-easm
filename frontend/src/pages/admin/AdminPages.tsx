import { useParams } from 'react-router'
import { EmptyState } from '../../components/feedback/States'
import { PageHeader, PlannedPanel } from '../PageHeader'

const adminPages: Record<string, { title: string; phase: string; summary: string }> = {
  organizations: {
    title: 'Organizations',
    phase: 'Phase C',
    summary: 'Create organisations, allowances, modules and subscriptions; open a workspace.',
  },
  users: {
    title: 'Users',
    phase: 'Phase C',
    summary: 'All users across organisations, invitations, roles and suspension.',
  },
  identifiers: {
    title: 'Identifiers',
    phase: 'Phase C',
    summary: 'Add identifiers and verify or reject them with evidence.',
  },
  subscriptions: {
    title: 'Subscriptions',
    phase: 'Phase C',
    summary: 'Plans, durations, renewals, pause/resume and history.',
  },
  takedowns: {
    title: 'Takedowns',
    phase: 'Phase H',
    summary: 'Takedown requests and Power of Attorney reviews from all organisations.',
  },
  activity: { title: 'Activity', phase: 'Phase C', summary: 'Platform-wide audit log.' },
  scans: {
    title: 'Scans & costs',
    phase: 'Phase E',
    summary: 'All scans, schedules, costs and the global kill switch.',
  },
  settings: {
    title: 'Platform settings',
    phase: 'Phase C',
    summary: 'Modules, plans, identifier types, scanners, risk scoring, feature flags.',
  },
}

export function AdminOverviewPage() {
  return (
    <>
      <PageHeader
        title="Overview"
        description="Platform administration across all organisations."
      />
      <PlannedPanel phase="Phase C">
        KPI cards, organisations snapshot and live recent activity (SRS 4.1).
      </PlannedPanel>
    </>
  )
}

export function AdminSectionPage() {
  const { section } = useParams()
  const page = section ? adminPages[section] : undefined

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
