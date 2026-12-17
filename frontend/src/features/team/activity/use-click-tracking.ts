import { useEffect, useRef } from 'react'
import { useLocation } from 'react-router'
import { recordClicks } from './api'
import type { ClickRecord } from './api'
import { clickedControl, controlLabel } from './click-label'
import { isTrackablePath, pageTitle } from './page-titles'

/** Clicks are sent every few seconds, or at once when this many are waiting (the API's batch limit). */
export const CLICK_FLUSH_MS = 4000
export const CLICK_BATCH = 25

/**
 * Records the controls a user clicks in the workspace (Audit Log → Admin / User Activity): the page and the
 * control's visible label, never anything typed. Clicks are collected and sent in small batches, and once more
 * when the tab is hidden or the workspace is left.
 */
export function useClickTracking(enabled: boolean) {
  const { pathname } = useLocation()
  const path = useRef(pathname)
  useEffect(() => {
    path.current = pathname
  }, [pathname])

  useEffect(() => {
    if (!enabled) return undefined
    let queue: ClickRecord[] = []

    const flush = () => {
      if (queue.length === 0) return
      const batch = queue.slice(0, CLICK_BATCH)
      queue = queue.slice(CLICK_BATCH)
      void recordClicks(batch)
    }

    const onClick = (event: MouseEvent) => {
      const control = clickedControl(event.target)
      const label = control && controlLabel(control)
      const page = path.current
      if (!label || !isTrackablePath(page)) return
      const heading = document.querySelector('main h1')?.textContent
      queue.push({ path: page, title: pageTitle(page, heading), label })
      if (queue.length >= CLICK_BATCH) flush()
    }

    const onHidden = () => {
      if (document.visibilityState === 'hidden') flush()
    }

    document.addEventListener('click', onClick, true)
    document.addEventListener('visibilitychange', onHidden)
    const timer = window.setInterval(flush, CLICK_FLUSH_MS)
    return () => {
      document.removeEventListener('click', onClick, true)
      document.removeEventListener('visibilitychange', onHidden)
      window.clearInterval(timer)
      flush()
    }
  }, [enabled])
}
