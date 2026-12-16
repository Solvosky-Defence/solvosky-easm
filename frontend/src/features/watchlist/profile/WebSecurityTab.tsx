import { ExternalLink } from 'lucide-react'
import { Link } from 'react-router'
import { ErrorState } from '../../../components/feedback/States'
import { Skeleton } from '../../../components/ui/Skeleton'
import { useModuleRegistry } from '../../catalog/api'
import type { AssetProfile } from './api'
import { useAssetWebSecurity } from './api'
import { WebCard } from './web/WebCard'
import { webCards } from './web/web-cards'

/**
 * Web Security of the asset's site: certificate, firewall, security headers, HTTPS, availability and admin pages
 * found under it, each as an animated card from the latest scans, with a link to the full Surface Intelligence view.
 */
export function WebSecurityTab({ profile }: { profile: AssetProfile }) {
  const { data, isLoading, error, refetch } = useAssetWebSecurity(profile.identifier.id)
  const { data: modules } = useModuleRegistry()
  const surface = modules?.find((m) => m.code === 'surfacewatch')
  const admin = surface?.subModules.find((s) => s.code === 'admin-portal')

  if (isLoading) {
    return (
      <div role="status" className="grid gap-4 md:grid-cols-2">
        <span className="sr-only">Loading web security…</span>
        {[0, 1, 2, 3].map((i) => (
          <Skeleton key={i} className="h-48 w-full" />
        ))}
      </div>
    )
  }

  if (error || !data) return <ErrorState error={error} onRetry={() => void refetch()} />

  const linkClass =
    'inline-flex items-center gap-1.5 text-muted-foreground transition-colors hover:text-foreground'

  return (
    <div className="space-y-4">
      <div className="grid gap-4 md:grid-cols-2">
        {webCards(data).map((card, i) => (
          <WebCard
            key={card.key}
            card={card}
            index={i}
            footer={
              card.key === 'admin' && data.admin.total > 0 && surface && admin ? (
                <Link to={`/app/m/${surface.routeKey}/${admin.routeKey}`} className={linkClass}>
                  View details in {admin.name}
                  <ExternalLink className="size-3.5" aria-hidden="true" />
                </Link>
              ) : undefined
            }
          />
        ))}
      </div>
      {surface && (
        <Link
          to={`/app/m/${surface.routeKey}`}
          className="flex items-center justify-between rounded-xl border border-border px-4 py-3 text-[13px] text-muted-foreground transition-colors hover:bg-accent hover:text-foreground"
        >
          Detailed assessment available in {surface.name}
          <ExternalLink className="size-4" aria-hidden="true" />
        </Link>
      )}
    </div>
  )
}
