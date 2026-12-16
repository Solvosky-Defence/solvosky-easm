import { Clock } from 'lucide-react'
import { useModuleRegistry } from '../../catalog/api'
import type { WatchListItem } from '../../workspace/api'
import type { TabSpec } from './asset-types'
import { FindingsTab } from './FindingsTab'

/**
 * A tab that lists the open alerts of some module checks (e.g. Open Ports). When none of its modules is live yet
 * (status "coming soon" in the module registry) it says so instead of showing an empty table.
 */
export function CheckTab({ item, tab }: { item: WatchListItem; tab: TabSpec }) {
  const { data: modules } = useModuleRegistry()
  const checks = tab.checks ?? []
  const codes = [...new Set(checks.map((c) => c.split('/')[0]))]
  const live = codes.some((code) => {
    const status = modules?.find((m) => m.code === code)?.status
    return status === 'Active' || status === 'Beta'
  })
  const names = codes.map((code) => modules?.find((m) => m.code === code)?.name ?? code)

  return (
    <div className="space-y-3">
      {tab.intro && <p className="text-[13px] text-muted-foreground">{tab.intro}</p>}
      {modules && !live ? (
        <section
          aria-label={`${tab.label} coming soon`}
          className="panel flex items-start gap-3 p-5 text-[13px]"
        >
          <Clock className="mt-0.5 size-5 shrink-0 text-amber" aria-hidden="true" />
          <div>
            <p className="font-semibold">Coming soon</p>
            <p className="mt-0.5 text-muted-foreground">
              {tab.label} is part of {names.join(' and ')}, which is not live yet. Results appear
              here automatically once it starts monitoring this asset.
            </p>
          </div>
        </section>
      ) : (
        <FindingsTab item={item} checks={checks} />
      )}
    </div>
  )
}
