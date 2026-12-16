import { AlertsByCheck } from './AlertsByCheck'
import type { AssetProfile } from './api'
import { FactList } from './FactList'
import { webFacts } from './rules'

/** Certificate, HTTPS and server facts of the host, and open alerts per security check. */
export function WebSecurityTab({ profile }: { profile: AssetProfile }) {
  return (
    <div className="grid gap-4 lg:grid-cols-2">
      <FactList title="Web Security" facts={webFacts(profile.host)} />
      <AlertsByCheck checks={profile.alertsByCheck} />
    </div>
  )
}
