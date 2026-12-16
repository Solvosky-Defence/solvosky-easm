import { useState } from 'react'
import { useSpiderBranch, useSpiderRoot } from './api'
import {
  buildColumns,
  filterIdentifiers,
  openedChain,
  PAGE_SIZE,
  SPIDER,
  togglePath,
} from './layout'
import { urgentBranch, urgentOnly } from './risk-filter'
import { buildScene } from './scene'
import type { PendingColumn } from './scene'
import { spiderRound } from './spider-round'
import { useSpiderMotion } from './use-spider-motion'
import { canvasWebs } from './web-geometry'

const NO_ALERTS = { critical: 0, high: 0, medium: 0, low: 0, total: 0 }

/**
 * Everything the SpiderMap shows, from the API and the user's choices: the opened path, search, "Critical and High
 * only", how many rows each column shows, the animation switch, and what follows from them (columns, layout, webs
 * sized by the attack surface, the spider's round, new things on show).
 */
export function useSpiderMap() {
  const root = useSpiderRoot()
  const [path, setPath] = useState<string[]>([])
  const [limits, setLimits] = useState<Record<number, number>>({})
  const [search, setSearch] = useState('')
  const [urgent, setUrgent] = useState(false)
  const [motion, setMotion] = useSpiderMotion()

  const organization = root.data?.organization ?? 'Organization'
  const all = root.data?.identifiers ?? []
  const alerts = root.data?.alerts ?? NO_ALERTS

  // Only identifiers with something under them have a branch to load.
  const branchId = all.find((n) => n.key === path[0] && n.childrenTotal > 0)?.key
  const branch = useSpiderBranch(branchId)

  const searched = filterIdentifiers(all, search)
  const identifiers = urgent ? urgentOnly(searched) : searched
  const shownBranch = branch.data && urgent ? urgentBranch(branch.data) : branch.data
  const columns = buildColumns(identifiers, shownBranch, path, limits)
  const chain = openedChain(columns, path)

  const pending: PendingColumn | undefined =
    chain[0] && chain[0].childrenTotal > 0 && !branch.data
      ? {
          level: 2,
          state: branch.error ? 'error' : 'loading',
          onRetry: () => void branch.refetch(),
        }
      : undefined

  const scene = buildScene(columns, path, pending?.level)
  const surface = {
    identifiers: all.length,
    hosts: all.reduce((sum, n) => sum + n.childrenTotal, 0),
  }
  const webs = canvasWebs(SPIDER.width, scene.height, { x: SPIDER.hub.x, y: scene.hubY }, surface)
  const round = spiderRound(webs, scene.patrol)
  const fresh = columns.reduce((sum, c) => sum + c.nodes.filter((n) => n.isNew).length, 0)

  /** Opens or closes a node; deeper columns go back to their first page. */
  function toggle(level: number, key: string) {
    setPath((now) => togglePath(now, level, key))
    setLimits((now) => Object.fromEntries(Object.entries(now).filter(([l]) => Number(l) <= level)))
  }

  /** Closes everything below a step of the trail (0 = the organisation). */
  function jump(depth: number) {
    setPath((now) => now.slice(0, depth))
    setLimits((now) =>
      Object.fromEntries(Object.entries(now).filter(([l]) => Number(l) <= depth + 1)),
    )
  }

  function more(level: number) {
    setLimits((now) => ({ ...now, [level]: (now[level] ?? PAGE_SIZE) + PAGE_SIZE }))
  }

  function changeSearch(text: string) {
    setSearch(text)
    setLimits((now) => ({ ...now, 1: PAGE_SIZE }))
  }

  return {
    root,
    organization,
    all,
    alerts,
    identifiers,
    path,
    chain,
    pending,
    scene,
    webs,
    round,
    fresh,
    search,
    urgent,
    motion,
    toggle,
    jump,
    more,
    changeSearch,
    setUrgent,
    setMotion,
  }
}
