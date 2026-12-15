import { describe, expect, it } from 'vitest'
import { groupTotal, share, WATCH_LIST_CATEGORIES, WATCH_LIST_GROUPS } from './groups'

describe('watch list groups', () => {
  it('puts every tab in exactly one summary card', () => {
    const inCards = WATCH_LIST_CATEGORIES.flatMap((c) => c.groups).sort()
    expect(inCards).toEqual(WATCH_LIST_GROUPS.map((g) => g.key).sort())
  })

  it('adds up tab counts and works out the share', () => {
    expect(groupTotal({ domains: 2, bin: 3 }, ['domains', 'bin', 'keywords'])).toBe(5)
    expect(groupTotal(undefined, ['domains'])).toBe(0)
    expect(share(9, 20)).toBe(45)
    expect(share(1, 0)).toBe(0)
  })
})
