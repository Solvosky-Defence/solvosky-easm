import { describe, expect, it } from 'vitest'
import { nextSort, parseTableParams, writeTableParams } from './table-params'

const options = { allowedSort: ['name', 'lastSeen'], defaultSort: '-lastSeen' } as const

describe('parseTableParams', () => {
  it('uses defaults for an empty URL', () => {
    expect(parseTableParams(new URLSearchParams(), options)).toEqual({
      page: 1,
      pageSize: 25,
      sort: '-lastSeen',
      search: undefined,
    })
  })

  it('reads valid values', () => {
    const params = parseTableParams(
      new URLSearchParams('page=3&pageSize=50&sort=name&search=%20api%20'),
      options,
    )

    expect(params).toEqual({ page: 3, pageSize: 50, sort: 'name', search: 'api' })
  })

  it('rejects unsafe or invalid values from the URL', () => {
    const params = parseTableParams(
      new URLSearchParams('page=-5&pageSize=1000&sort=password&search=' + 'x'.repeat(500)),
      options,
    )

    expect(params.page).toBe(1)
    expect(params.pageSize).toBe(25)
    expect(params.sort).toBe('-lastSeen')
    expect(params.search).toHaveLength(100)
  })

  it('caps the page number', () => {
    expect(parseTableParams(new URLSearchParams('page=999999'), options).page).toBe(100_000)
  })
})

describe('writeTableParams', () => {
  it('omits default values and keeps other query params', () => {
    const next = writeTableParams(
      new URLSearchParams('status=Open'),
      { page: 1, pageSize: 25, sort: '-lastSeen', search: undefined },
      options,
    )

    expect(next.toString()).toBe('status=Open')
  })

  it('writes non-default values', () => {
    const next = writeTableParams(
      new URLSearchParams(),
      { page: 2, pageSize: 50, sort: 'name', search: 'api' },
      options,
    )

    expect(next.get('page')).toBe('2')
    expect(next.get('pageSize')).toBe('50')
    expect(next.get('sort')).toBe('name')
    expect(next.get('search')).toBe('api')
  })
})

describe('nextSort', () => {
  it('toggles between ascending and descending', () => {
    expect(nextSort(undefined, 'name')).toBe('name')
    expect(nextSort('name', 'name')).toBe('-name')
    expect(nextSort('-name', 'name')).toBe('name')
    expect(nextSort('lastSeen', 'name')).toBe('name')
  })
})
