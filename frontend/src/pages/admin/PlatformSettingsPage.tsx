import { useSearchParams } from 'react-router'
import {
  GeneralSettingsTab,
  ModuleSettingsTab,
  ScanningSettingsTab,
} from '../../features/admin/settings'
import { IdentifierTypesTab, PlanSettingsTab } from '../../features/admin/settings-catalogues'
import { IntegrationsTab, SuperAdminsTab } from '../../features/admin/settings-security'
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

/** CPanel → Platform settings (SRS 4.9). The open tab is part of the address, so it can be linked and reloaded. */
export function PlatformSettingsPage() {
  const [params, setParams] = useSearchParams()
  const active: Tab = TABS.find((t) => t.key === params.get('tab'))?.key ?? 'general'

  return (
    <>
      <AdminHeading
        title="Platform settings"
        description="Settings for the whole platform. Changes apply to every organization and are recorded in Activity."
      />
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
