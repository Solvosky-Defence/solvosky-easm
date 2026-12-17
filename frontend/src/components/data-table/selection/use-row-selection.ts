import { useCallback, useMemo, useState } from 'react'

/** Most rows one bulk action may touch (the API refuses more). */
export const MAX_SELECTED = 500

/** Rows ticked in a table (by finding ID), kept across pages until the search or filters change. */
export interface RowSelection {
  selected: ReadonlySet<string>
  count: number
  /** No more rows can be ticked. */
  full: boolean
  has: (id: string) => boolean
  toggle: (id: string) => void
  /** Ticks or unticks these rows (e.g. every row on the page); stops at {@link MAX_SELECTED}. */
  setMany: (ids: readonly string[], on: boolean) => void
  clear: () => void
}

/**
 * Selection of table rows. `scope` names what the table shows (sub-module, search, filters); when it changes the
 * selection is cleared, so a bulk action never touches rows the user can no longer see.
 */
export function useRowSelection(scope: string): RowSelection {
  const [state, setState] = useState<{ scope: string; ids: ReadonlySet<string> }>(() => ({
    scope,
    ids: new Set(),
  }))
  const ids = state.scope === scope ? state.ids : EMPTY
  if (state.scope !== scope) setState({ scope, ids: EMPTY })

  const update = useCallback(
    (change: (next: Set<string>) => void) =>
      setState((s) => {
        const next = new Set(s.scope === scope ? s.ids : EMPTY)
        change(next)
        return { scope, ids: next }
      }),
    [scope],
  )

  const toggle = useCallback(
    (id: string) =>
      update((next) => {
        if (next.has(id)) next.delete(id)
        else if (next.size < MAX_SELECTED) next.add(id)
      }),
    [update],
  )

  const setMany = useCallback(
    (list: readonly string[], on: boolean) =>
      update((next) => {
        for (const id of list) {
          if (!on) next.delete(id)
          else if (next.size < MAX_SELECTED) next.add(id)
        }
      }),
    [update],
  )

  const clear = useCallback(() => update((next) => next.clear()), [update])

  return useMemo(
    () => ({
      selected: ids,
      count: ids.size,
      full: ids.size >= MAX_SELECTED,
      has: (id: string) => ids.has(id),
      toggle,
      setMany,
      clear,
    }),
    [ids, toggle, setMany, clear],
  )
}

const EMPTY: ReadonlySet<string> = new Set()
