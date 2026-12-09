import type { CSSProperties, ReactNode } from 'react'
import { cn } from '../../lib/cn'

// Skeleton loaders (SRS FR-UI-07, loading state): grey shapes in the size of the content that is loading, so the
// page keeps its layout and does not jump when data arrives. Every group announces "Loading…" once to screen
// readers; the shapes themselves are hidden from them. The shimmer stops for users who prefer reduced motion.

/** One placeholder shape. Size it with classes (h-4 w-32 …) like the content it stands for. */
export function Skeleton({ className, style }: { className?: string; style?: CSSProperties }) {
  return (
    <span aria-hidden="true" className={cn('skeleton block rounded-md', className)} style={style} />
  )
}

/** Wraps skeleton shapes: one "Loading…" announcement for the whole group. */
export function SkeletonGroup({
  label = 'Loading…',
  className,
  children,
}: {
  label?: string
  className?: string
  children: ReactNode
}) {
  return (
    <div role="status" aria-busy="true" className={className}>
      <span className="sr-only">{label}</span>
      {children}
    </div>
  )
}

/** Varying widths so skeleton text looks like real text, stable per row and column. */
const WIDTHS = ['72%', '55%', '86%', '64%', '48%', '78%', '60%', '90%']
const skeletonWidth = (row: number, column: number) =>
  WIDTHS[(row * 3 + column * 5) % WIDTHS.length]

/**
 * Body rows for a table that is loading: rendered inside the real <tbody>, under the real header, so the columns
 * keep their widths. `columns` = number of visible columns.
 */
export function SkeletonRows({
  columns,
  rows = 6,
  cellClassName = 'px-4 py-3.5',
}: {
  columns: number
  rows?: number
  cellClassName?: string
}) {
  return (
    <>
      {Array.from({ length: rows }, (_, r) => (
        <tr key={r} aria-hidden="true" className="border-b border-border/60 last:border-b-0">
          {Array.from({ length: Math.max(1, columns) }, (_, c) => (
            <td key={c} className={cellClassName}>
              <Skeleton className="h-3.5" style={{ width: skeletonWidth(r, c) }} />
            </td>
          ))}
        </tr>
      ))}
    </>
  )
}

/** Row used inside a <tbody> to announce loading once (the skeleton rows are hidden from screen readers). */
export function SkeletonStatusRow({
  columns,
  label = 'Loading…',
}: {
  columns: number
  label?: string
}) {
  return (
    <tr className="sr-only">
      <td colSpan={Math.max(1, columns)} role="status">
        {label}
      </td>
    </tr>
  )
}

/** A table with header and rows of placeholders, for pages that have no table header yet. */
export function TableSkeleton({
  columns = 6,
  rows = 6,
  label,
}: {
  columns?: number
  rows?: number
  label?: string
}) {
  return (
    <SkeletonGroup label={label} className="panel overflow-hidden">
      <div className="flex items-center justify-between gap-3 border-b border-border/70 px-4 py-3">
        <div className="space-y-2">
          <Skeleton className="h-4 w-40" />
          <Skeleton className="h-3 w-64" />
        </div>
        <Skeleton className="h-8 w-56 rounded-full" />
      </div>
      <table className="w-full">
        <thead className="border-b border-border bg-surface-2">
          <tr>
            {Array.from({ length: columns }, (_, c) => (
              <th key={c} className="px-4 py-3">
                <Skeleton className="h-2.5 w-16" />
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          <SkeletonRows columns={columns} rows={rows} />
        </tbody>
      </table>
    </SkeletonGroup>
  )
}

/** Stat card placeholder (same box as StatCard). */
export function StatCardSkeleton() {
  return (
    <div className="panel flex flex-col gap-2.5 p-4" aria-hidden="true">
      <Skeleton className="h-2.5 w-28" />
      <Skeleton className="h-8 w-16" />
      <Skeleton className="h-3 w-40" />
    </div>
  )
}

/** Chart area placeholder: bars for bar and line charts, a ring for donut charts. */
export function ChartSkeleton({ kind = 'bar' }: { kind?: 'bar' | 'donut' | 'line' }) {
  if (kind === 'donut') {
    return (
      <SkeletonGroup className="flex h-44 items-center justify-center gap-8">
        <span
          aria-hidden="true"
          className="skeleton block size-32 rounded-full [mask:radial-gradient(circle,transparent_55%,#000_56%)]"
        />
        <div className="space-y-2.5">
          {[0, 1, 2, 3].map((i) => (
            <Skeleton key={i} className="h-3" style={{ width: 72 + i * 8 }} />
          ))}
        </div>
      </SkeletonGroup>
    )
  }

  const heights = [45, 70, 35, 85, 55, 65, 40, 75, 50, 60]
  return (
    <SkeletonGroup className="flex h-44 items-end gap-2 px-2 pb-2">
      {heights.map((h, i) => (
        <Skeleton
          key={i}
          className="flex-1 rounded-t-md rounded-b-none"
          style={{ height: `${h}%` }}
        />
      ))}
    </SkeletonGroup>
  )
}

/** List of activity-style lines (dot, text, sub-text). */
export function ListSkeleton({ rows = 5 }: { rows?: number }) {
  return (
    <SkeletonGroup className="divide-y divide-border/60">
      {Array.from({ length: rows }, (_, i) => (
        <div key={i} className="flex gap-3 px-5 py-3" aria-hidden="true">
          <Skeleton className="mt-1 size-2 shrink-0 rounded-full" />
          <div className="flex-1 space-y-2">
            <Skeleton className="h-3.5" style={{ width: skeletonWidth(i, 0) }} />
            <Skeleton className="h-2.5 w-32" />
          </div>
        </div>
      ))}
    </SkeletonGroup>
  )
}

/** Label / value pairs (details drawers and dialogs). */
export function FactsSkeleton({ rows = 6, className }: { rows?: number; className?: string }) {
  return (
    <SkeletonGroup className={cn('divide-y divide-border/60', className)}>
      {Array.from({ length: rows }, (_, i) => (
        <div
          key={i}
          className="grid grid-cols-[9rem_minmax(0,1fr)] gap-3 py-2.5"
          aria-hidden="true"
        >
          <Skeleton className="h-2.5 w-20" />
          <Skeleton className="h-3" style={{ width: skeletonWidth(i, 2) }} />
        </div>
      ))}
    </SkeletonGroup>
  )
}

/** Page title block (breadcrumb, icon, title, description, actions). */
export function PageHeaderSkeleton() {
  return (
    <div className="mb-5 flex flex-wrap items-end justify-between gap-4" aria-hidden="true">
      <div className="flex items-center gap-3">
        <Skeleton className="size-10 rounded-xl" />
        <div className="space-y-2">
          <Skeleton className="h-2.5 w-32" />
          <Skeleton className="h-6 w-56" />
          <Skeleton className="h-3 w-72" />
        </div>
      </div>
      <div className="flex gap-2">
        <Skeleton className="h-8 w-28 rounded-lg" />
        <Skeleton className="h-8 w-28 rounded-lg" />
      </div>
    </div>
  )
}

/** Panel frame with a title placeholder around skeleton content. */
export function PanelSkeleton({
  children,
  className,
}: {
  children: ReactNode
  className?: string
}) {
  return (
    <section className={cn('panel flex flex-col overflow-hidden', className)} aria-hidden="true">
      <header className="space-y-2 border-b border-border/70 px-4 py-3">
        <Skeleton className="h-3.5 w-36" />
        <Skeleton className="h-2.5 w-52" />
      </header>
      <div className="p-4">{children}</div>
    </section>
  )
}

/** Whole module page while the module list and permissions load: header, 4 cards, 2 charts, table. */
export function ModulePageSkeleton() {
  return (
    <SkeletonGroup label="Loading module…">
      <PageHeaderSkeleton />
      <div className="space-y-4">
        <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
          {[0, 1, 2, 3].map((i) => (
            <StatCardSkeleton key={i} />
          ))}
        </div>
        <div className="grid gap-4 lg:grid-cols-2">
          <PanelSkeleton>
            <ChartSkeleton kind="donut" />
          </PanelSkeleton>
          <PanelSkeleton>
            <ChartSkeleton />
          </PanelSkeleton>
        </div>
        <div aria-hidden="true">
          <TableSkeleton columns={7} rows={6} />
        </div>
      </div>
    </SkeletonGroup>
  )
}

/** Detail page (CPanel organization): heading, stat cards, tab bar, table. */
export function DetailPageSkeleton() {
  return (
    <SkeletonGroup label="Loading details…">
      <div className="mb-6 space-y-2.5" aria-hidden="true">
        <Skeleton className="h-3 w-24" />
        <Skeleton className="h-3 w-40" />
        <Skeleton className="h-8 w-72" />
        <Skeleton className="h-3.5 w-96 max-w-full" />
      </div>
      <div className="mb-5 grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
        {[0, 1, 2, 3].map((i) => (
          <StatCardSkeleton key={i} />
        ))}
      </div>
      <div className="mb-4 flex gap-2" aria-hidden="true">
        {[0, 1, 2, 3, 4].map((i) => (
          <Skeleton key={i} className="h-8 w-24 rounded-full" />
        ))}
      </div>
      <div aria-hidden="true">
        <TableSkeleton columns={6} rows={5} />
      </div>
    </SkeletonGroup>
  )
}

/** Navigation entries while the module menu loads (sidebar). */
export function NavSkeleton({ items = 5 }: { items?: number }) {
  return (
    <SkeletonGroup label="Loading modules…" className="space-y-1 px-2 py-1">
      {Array.from({ length: items }, (_, i) => (
        <div key={i} className="flex items-center gap-3 py-2" aria-hidden="true">
          <Skeleton className="size-4 rounded" />
          <Skeleton className="h-3" style={{ width: 80 + ((i * 23) % 50) }} />
        </div>
      ))}
    </SkeletonGroup>
  )
}

/** Full app shell (sidebar, header, content) while the session is checked. */
export function AppShellSkeleton() {
  return (
    <SkeletonGroup
      label="Checking your session…"
      className="flex h-screen gap-3 overflow-hidden bg-background p-3"
    >
      <aside
        className="hidden w-64 shrink-0 flex-col gap-6 rounded-3xl border border-border bg-surface p-4 md:flex"
        aria-hidden="true"
      >
        <div className="flex items-center gap-2">
          <Skeleton className="size-8 rounded-lg" />
          <Skeleton className="h-4 w-28" />
        </div>
        {[4, 6, 5].map((count, s) => (
          <div key={s} className="space-y-3">
            <Skeleton className="h-2.5 w-24" />
            {Array.from({ length: count }, (_, i) => (
              <div key={i} className="flex items-center gap-3">
                <Skeleton className="size-4 rounded" />
                <Skeleton className="h-3" style={{ width: 90 + ((i * 29) % 60) }} />
              </div>
            ))}
          </div>
        ))}
      </aside>
      <div className="flex flex-1 flex-col">
        <header
          className="flex h-16 items-center justify-between border-b border-border px-6"
          aria-hidden="true"
        >
          <Skeleton className="h-9 w-64 rounded-xl" />
          <div className="flex gap-2">
            <Skeleton className="size-9 rounded-xl" />
            <Skeleton className="size-9 rounded-xl" />
            <Skeleton className="h-9 w-36 rounded-xl" />
          </div>
        </header>
        <main className="flex-1 overflow-hidden p-6">
          <PageHeaderSkeleton />
          <div className="mb-4 grid gap-3 sm:grid-cols-2 xl:grid-cols-4" aria-hidden="true">
            {[0, 1, 2, 3].map((i) => (
              <StatCardSkeleton key={i} />
            ))}
          </div>
          <div aria-hidden="true">
            <TableSkeleton columns={6} rows={5} />
          </div>
        </main>
      </div>
    </SkeletonGroup>
  )
}
