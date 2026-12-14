import type { CellKind, ColumnSpec, ResultRow } from './types'

/**
 * Column kinds that get a filter dropdown: short values that repeat across rows (services, ports, providers,
 * check results …). Status and severity have their own filters; IDs, assets, dates, long text, scores and actions don't
 * repeat or aren't values to pick from – the search box covers them.
 */
const FILTER_KINDS: ReadonlySet<CellKind> = new Set<CellKind>([
  'text',
  'muted',
  'mono',
  'monoStrong',
  'tags',
  'hostList',
  'check',
  'verdict',
  'privacy',
  'ssl',
  'liveState',
  'grade',
])

/** Columns that are always shown: the Alert ID (opens the row) and the actions. */
const FIXED_KINDS: ReadonlySet<CellKind> = new Set<CellKind>(['id', 'actions'])

export const MAX_OPTIONS = 50

/** A value of a column and how many rows show it. */
export interface ColumnOption {
  name: string
  value: number
}

/** Columns with a filter dropdown (by their kind). */
export function filterableColumns(columns: readonly ColumnSpec[]): ColumnSpec[] {
  return columns.filter((c) => FILTER_KINDS.has(c.kind))
}

/** Columns the user can hide or show again: every column except the Alert ID and the actions. */
export function hideableColumns(columns: readonly ColumnSpec[]): ColumnSpec[] {
  return columns.filter((c) => !FIXED_KINDS.has(c.kind))
}

/** The texts a cell shows: a string, a number, or each item of a list. */
export function cellValues(value: unknown): string[] {
  if (Array.isArray(value)) return value.map(String)
  if (value === undefined || value === null || value === '') return []
  return [String(value)]
}

/** Values of each column across the rows, most common first (browser mode; the API sends them in server mode). */
export function columnOptions(
  rows: readonly ResultRow[],
  keys: readonly string[],
): Record<string, ColumnOption[]> {
  const result: Record<string, ColumnOption[]> = {}
  for (const key of keys) {
    const counts = new Map<string, number>()
    for (const row of rows) {
      for (const value of new Set(cellValues(row[key]))) {
        if (value === '—' || value.length > 120) continue
        counts.set(value, (counts.get(value) ?? 0) + 1)
      }
    }
    result[key] = [...counts]
      .map(([name, value]) => ({ name, value }))
      .sort((a, b) => b.value - a.value || a.name.localeCompare(b.name))
      .slice(0, MAX_OPTIONS)
  }
  return result
}

/** True when the row shows the chosen value in every filtered column (same rule as the API, case-insensitive). */
export function matchesColumns(row: ResultRow, selected: Record<string, string>): boolean {
  return Object.entries(selected).every(
    ([key, wanted]) =>
      wanted === '' ||
      cellValues(row[key]).some(
        (v) => v.localeCompare(wanted, undefined, { sensitivity: 'accent' }) === 0,
      ),
  )
}
