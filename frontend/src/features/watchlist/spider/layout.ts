import { formatIst } from '../../../lib/datetime'
import { alertShort } from '../graph/layout'
import type { SpiderNode } from './api'

/** Geometry of the SpiderMap canvas (SVG units). One column per level to the right of the organisation hub. */
export const SPIDER = {
  width: 1400,
  row: 52,
  cardHeight: 42,
  headerHeight: 34,
  pad: 22,
  minHeight: 420,
  hub: { x: 84, r: 46 },
  columns: [
    { x: 196, width: 260, title: 'Identifiers' },
    { x: 526, width: 280, title: 'Hosts' },
    { x: 876, width: 210, title: 'IP addresses' },
    { x: 1146, width: 236, title: 'Network (ASN)' },
  ],
} as const

/** How many nodes a column shows before "Show more". */
export const PAGE_SIZE = 20

export interface SpiderColumn {
  /** 1 = identifiers, 2 = hosts, 3 = IPs, 4 = networks. */
  level: number
  /** Key of the opened node this column hangs from ("org" for identifiers). */
  parentKey: string
  /** Nodes drawn in this column. */
  nodes: SpiderNode[]
  /** Loaded nodes not drawn yet ("Show more"). */
  hiddenLoaded: number
  /** Nodes that exist but were not sent to the map (listed on the asset page). */
  hiddenOnServer: number
}

/** Identifiers whose name or type contains the search text (case-insensitive). */
export function filterIdentifiers(identifiers: SpiderNode[], search: string): SpiderNode[] {
  const text = search.trim().toLowerCase()
  if (!text) return identifiers
  return identifiers.filter(
    (n) => n.label.toLowerCase().includes(text) || (n.detail ?? '').toLowerCase().includes(text),
  )
}

/**
 * The columns to draw for the opened path (pure). The identifiers column is always there; each opened node adds the
 * column of its children. A path entry that is no longer drawn (filtered out or beyond "Show more") ends the chain.
 */
export function buildColumns(
  identifiers: SpiderNode[],
  branch: SpiderNode | undefined,
  path: string[],
  limits: Record<number, number>,
): SpiderColumn[] {
  const columns: SpiderColumn[] = [column(1, 'org', identifiers, identifiers.length, limits)]
  const opened = path[0]
  if (!opened || !branch || branch.key !== opened) return columns
  if (!columns[0]!.nodes.some((n) => n.key === opened)) return columns

  let parent: SpiderNode = branch
  for (let level = 2; level <= 4; level++) {
    const next = column(level, parent.key, parent.children, parent.childrenTotal, limits)
    if (next.nodes.length === 0 && next.hiddenOnServer === 0) break
    columns.push(next)
    const key = path[level - 1]
    const child = key ? next.nodes.find((n) => n.key === key) : undefined
    if (!child) break
    parent = child
  }
  return columns
}

function column(
  level: number,
  parentKey: string,
  all: SpiderNode[],
  total: number,
  limits: Record<number, number>,
): SpiderColumn {
  const limit = limits[level] ?? PAGE_SIZE
  const nodes = all.slice(0, limit)
  return {
    level,
    parentKey,
    nodes,
    hiddenLoaded: all.length - nodes.length,
    hiddenOnServer: Math.max(0, total - all.length),
  }
}

/** Rows a column takes: its nodes plus one "more" row when anything is hidden. */
export function columnRows(c: SpiderColumn): number {
  return c.nodes.length + (c.hiddenLoaded > 0 || c.hiddenOnServer > 0 ? 1 : 0)
}

/** Canvas height: room for the tallest column, never smaller than the minimum. */
export function spiderHeight(columns: SpiderColumn[]): number {
  const rows = Math.max(1, ...columns.map(columnRows))
  return Math.max(SPIDER.minHeight, SPIDER.headerHeight + SPIDER.pad * 2 + rows * SPIDER.row)
}

/** Top of each row of a column, the whole stack centred on the canvas below the headers. */
export function rowTops(rows: number, height: number): number[] {
  const body = height - SPIDER.headerHeight
  const stack = rows * SPIDER.row
  const start = SPIDER.headerHeight + Math.max(SPIDER.pad, (body - stack) / 2)
  return Array.from({ length: rows }, (_, i) => start + i * SPIDER.row)
}

/** A soft "spider leg": leaves the parent flat and lands flat on the child. */
export function legPath(x1: number, y1: number, x2: number, y2: number): string {
  const mid = (x1 + x2) / 2
  return `M ${x1} ${y1} C ${mid} ${y1}, ${mid} ${y2}, ${x2} ${y2}`
}

/** Opening a node at a level replaces everything below it; opening the open one again closes it. */
export function togglePath(path: string[], level: number, key: string): string[] {
  if (path[level - 1] === key) return path.slice(0, level - 1)
  return [...path.slice(0, level - 1), key]
}

const TYPE_LABELS: Record<string, string> = {
  domain: 'Domain',
  subdomain: 'Subdomain',
  'ip-address': 'IP address',
  'android-app-url': 'Android app',
  'ios-app-url': 'iOS app',
  'social-media-url': 'Social media',
  'vip-email': 'VIP email',
  keyword: 'Keyword',
  'bin-number': 'BIN',
}

/** "Domain", "Email ID"… from an identifier type code (unknown codes are shown tidied up). */
export function typeLabel(type: string | null): string {
  if (!type) return 'Identifier'
  return TYPE_LABELS[type] ?? type.replace(/[-_]/g, ' ').replace(/^\w/, (c) => c.toUpperCase())
}

/** Second line of a node: what it is and its open alerts. */
export function nodeCaption(node: SpiderNode): string {
  const alerts = alertShort(node.alerts) || 'No open alerts'
  switch (node.kind) {
    case 'identifier':
      return `${typeLabel(node.detail)} · ${alerts}`
    case 'asn':
      return node.detail ?? 'Network'
    default:
      return node.detail ? `${node.detail} · ${alerts}` : alerts
  }
}

/** What opening a node shows, for its button and screen readers ("25 hosts", "2 IPs", "Network"). */
export function childrenText(node: SpiderNode): string {
  const n = node.childrenTotal
  if (n === 0) return ''
  if (node.kind === 'ip' || (node.kind === 'identifier' && node.detail === 'ip-address'))
    return 'Network'
  const noun = node.kind === 'identifier' ? 'host' : 'IP'
  return `${n.toLocaleString('en-IN')} ${noun}${n === 1 ? '' : 's'}`
}

const COLUMN_TITLES: Record<SpiderNode['kind'], string> = {
  identifier: 'Identifiers',
  domain: 'Hosts',
  subdomain: 'Hosts',
  ip: 'IP addresses',
  asn: 'Network (ASN)',
}

/** Header of a column, from what is in it (an IP identifier opens straight to its network). */
export function columnTitle(c: SpiderColumn): string {
  const kind = c.nodes[0]?.kind
  return kind ? COLUMN_TITLES[kind] : (SPIDER.columns[c.level - 1]?.title ?? '')
}

/** Text of the "more" row under a column, or nothing when the whole list is drawn. */
export function moreText(c: SpiderColumn): string | undefined {
  if (c.hiddenLoaded > 0) {
    const next = Math.min(PAGE_SIZE, c.hiddenLoaded)
    return `Show ${next.toLocaleString('en-IN')} more of ${c.hiddenLoaded.toLocaleString('en-IN')}`
  }
  if (c.hiddenOnServer > 0) {
    return `+${c.hiddenOnServer.toLocaleString('en-IN')} more – open the asset page`
  }
  return undefined
}

/** The opened nodes, from the identifier down, as far as they are drawn. */
export function openedChain(columns: SpiderColumn[], path: string[]): SpiderNode[] {
  const chain: SpiderNode[] = []
  for (let i = 0; i < path.length; i++) {
    const node = columns[i]?.nodes.find((n) => n.key === path[i])
    if (!node) break
    chain.push(node)
  }
  return chain
}

const KIND_LABELS: Record<SpiderNode['kind'], string> = {
  identifier: 'Identifier',
  domain: 'Main domain',
  subdomain: 'Subdomain',
  ip: 'IP address',
  asn: 'Network',
}

/** What a node is, for the details strip: "Identifier · Domain", "Subdomain", "Network"… */
export function kindText(node: SpiderNode): string {
  return node.kind === 'identifier'
    ? `${KIND_LABELS.identifier} · ${typeLabel(node.detail)}`
    : KIND_LABELS[node.kind]
}

/** Facts under a node's name in the details strip: where it is, whether it is new, when it was last scanned. */
export function detailFacts(node: SpiderNode): string[] {
  const opens = childrenText(node)
  return [
    node.kind === 'asn' || node.kind === 'ip' ? node.detail : null,
    node.isNew ? 'New since the last scan' : null,
    node.kind === 'identifier'
      ? `Last scanned ${node.lastScannedAt ? formatIst(node.lastScannedAt) : 'not yet'}`
      : null,
    opens ? `Opens ${opens}` : null,
  ].filter((fact): fact is string => Boolean(fact))
}

/** When a card starts sliding in: after the legs begin to draw, one after another, capped so long lists stay quick. */
export function cardDelay(index: number): number {
  return Math.min(300 + index * 35, 900)
}
