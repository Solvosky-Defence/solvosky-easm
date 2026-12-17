import { useEffect } from 'react'
import { useLocation } from 'react-router'
import { recordPageView } from './api'
import { isTrackablePath, pageTitle } from './page-titles'

/** Time the page has to settle (and render its heading) before the view is recorded. */
export const PAGE_VIEW_DELAY_MS = 800

/**
 * Records each workspace page the user opens, for the organisation's activity log. The API ignores repeats of the
 * same page within a minute; only the path and its title are sent (no query string, nothing typed on the page).
 */
export function usePageViewTracking(enabled: boolean) {
  const { pathname } = useLocation()

  useEffect(() => {
    if (!enabled || !isTrackablePath(pathname)) return undefined
    const id = window.setTimeout(() => {
      const heading = document.querySelector('main h1')?.textContent
      void recordPageView(pathname, pageTitle(pathname, heading))
    }, PAGE_VIEW_DELAY_MS)
    return () => window.clearTimeout(id)
  }, [enabled, pathname])
}
