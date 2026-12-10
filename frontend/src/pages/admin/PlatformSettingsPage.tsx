import { useSearchParams } from 'react-router'
import {
  IdentifierTypesTab,
  PlanSettingsTab,
} from '../../features/admin/platform-settings/CatalogueTabs'
import {
  GeneralSettingsTab,
  ModuleSettingsTab,
  ScanningSettingsTab,
} from '../../features/admin/platform-settings/MainTabs'
import {
  IntegrationsTab,
  SuperAdminsTab,
} from '../../features/admin/platform-settings/SecurityTabs'
import { AdminHeading, TabBar } from '../../features/admin/ui'

const TABS = [
  { key: 'general', label: 'General' },
  { key: 'modules', label: 'Modules' },
  { key: 'scanning', label: 'Scanning' },
  { key: 'plans', label: 'Plans' },
  { key: 'identifier-types', label: 'Identifier types' },
  { key: 'providers', label: 'Providers and e-mail' },
  { key: 'super-admins', label: 'Super Admins' },
] as const

type Tab = (typeof TABS)[number]['key']

/**
 * CPanel → Platform settings (SRS 4.9): TEMPLATE only. Every tab shows example data; no API is called and nothing is
 * saved. What each control has to do is written down in docs/platform-settings.md.
 */
export function PlatformSettingsPage() {
  const [params, setParams] = useSearchParams()
  const active: Tab = TABS.find((t) => t.key === params.get('tab'))?.key ?? 'general'

  return (
    <>
      <AdminHeading
        title="Platform settings"
        description="Settings for the whole platform, for every organization."
      />
      <p
        role="note"
        className="mb-5 rounded-xl border border-amber/30 bg-amber/10 px-4 py-2.5 text-[12.5px] text-amber"
      >
        <b>Template, not connected yet.</b> All values are examples. You can try the fields, but
        nothing is saved and the platform does not change.
      </p>
      <TabBar
        tabs={[...TABS]}
        active={active}
        onChange={(tab) => setParams(tab === 'general' ? {} : { tab }, { replace: true })}
      />
      {active === 'general' && <GeneralSettingsTab />}
      {active === 'modules' && <ModuleSettingsTab />}
      {active === 'scanning' && <ScanningSettingsTab />}
      {active === 'plans' && <PlanSettingsTab />}
      {active === 'identifier-types' && <IdentifierTypesTab />}
      {active === 'providers' && <IntegrationsTab />}
      {active === 'super-admins' && <SuperAdminsTab />}
    </>
  )
}
