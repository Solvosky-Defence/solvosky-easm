import { useParams } from 'react-router'
import { EmptyState } from '../../components/feedback/States'
import { PageHeader, PlannedPanel } from '../PageHeader'

// CPanel sections that are not built yet. Built modules have their own pages (OverviewPage, OrganizationsPage,
// OrganizationDetailPage, ModulePages).
const plannedPages: Record<string, { title: string; phase: string; summary: string }> = {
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

export function AdminSectionPage() {
  const { section } = useParams()
  const page = section ? plannedPages[section] : undefined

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
