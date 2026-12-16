import { describe, expect, it } from 'vitest'
import { GROUPS_WITH_FINDINGS, WATCH_LIST_GROUPS } from './groups'

describe('watch list groups', () => {
  it('has one tab per identifier kind, each key unique', () => {
    const keys = WATCH_LIST_GROUPS.map((g) => g.key)
    expect(new Set(keys).size).toBe(keys.length)
    expect(keys).toContain('domains')
  })

  it('shows found subdomains and IPs only on tabs of names and addresses', () => {
    expect(GROUPS_WITH_FINDINGS.every((g) => WATCH_LIST_GROUPS.some((t) => t.key === g))).toBe(true)
    expect(GROUPS_WITH_FINDINGS).not.toContain('keywords')
  })
})
