import { ListChecks, Network } from 'lucide-react'

/** AssetScope has two pages: the Watchlist (cards, charts and tables) and the SpiderMap (drill-down map). */
export const ASSET_SCOPE_PAGES = [
  { to: '/app/ops/watch-list', label: 'Watchlist', icon: ListChecks },
  { to: '/app/ops/spider-map', label: 'SpiderMap', icon: Network },
] as const

/** The current page is one of AssetScope's (including an asset's detail page under the Watchlist). */
export function isAssetScopePath(pathname: string): boolean {
  return ASSET_SCOPE_PAGES.some(
    (page) => pathname === page.to || pathname.startsWith(`${page.to}/`),
  )
}
