import { describe, expect, it } from 'vitest'
import { movedPage } from './moved-pages'

describe('moved module pages', () => {
  it('sends old links to the new module page', () => {
    expect(movedPage('infrasight', 'tech-stack')).toBe('/app/m/assetscope/tech-stack')
    expect(movedPage('infrasight', 'historic-ip')).toBe('/app/m/assetscope/historic-ip')
    expect(movedPage('infrasight', undefined)).toBe('/app/m/assetscope/tech-stack')
    expect(movedPage('vulnintel', 'admin-portal')).toBe('/app/m/surfacewatch/admin-portal')
  })

  it('leaves every other page alone', () => {
    expect(movedPage('vulnintel', 'vulnerabilities')).toBeNull()
    expect(movedPage('assetscope', 'tech-stack')).toBeNull()
    expect(movedPage(undefined, undefined)).toBeNull()
  })
})
