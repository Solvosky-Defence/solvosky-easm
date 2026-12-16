/** "Critical and High only" view of the SpiderMap (pure, unit-tested). */
import { riskOf } from '../graph/layout'
import type { SpiderNode } from './api'

/** A node worth showing in the focused view: it has critical or high alerts. */
export function isUrgent(node: SpiderNode): boolean {
  const risk = riskOf(node.alerts)
  return risk === 'critical' || risk === 'high'
}

/**
 * Keeps only urgent nodes, at every level, and counts children again from what is left (so "Show more" and the
 * counts on the cards match what is drawn). A network under a kept IP stays, since it has no alerts of its own.
 */
export function urgentOnly(nodes: SpiderNode[]): SpiderNode[] {
  return nodes.filter(isUrgent).map(urgentBranch)
}

/** The same node with only its urgent children (networks are always kept). */
export function urgentBranch(node: SpiderNode): SpiderNode {
  const children = node.children.every((c) => c.kind === 'asn')
    ? node.children
    : urgentOnly(node.children)
  return {
    ...node,
    children,
    childrenTotal: node.children.length === 0 ? node.childrenTotal : children.length,
  }
}
