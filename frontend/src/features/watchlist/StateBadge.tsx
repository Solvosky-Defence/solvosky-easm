import { Badge } from '../../components/ui/Badge'
import type { AssetState } from './api'
import { STATE_LABELS, STATE_TONES } from './format'

/** New / Active / Inactive pill for a subdomain (inactive = no longer resolves in DNS). */
export function StateBadge({ state }: { state: AssetState }) {
  return (
    <Badge
      tone={STATE_TONES[state]}
      dot
      className="rounded-full px-2.5 py-1 text-[11.5px] font-medium normal-case tracking-normal"
    >
      {STATE_LABELS[state]}
    </Badge>
  )
}
