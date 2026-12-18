import { describe, expect, it } from 'vitest'
import { moduleLabel, stepLabel } from './scans'

const names = {
  nameOf: (code: string) => ({ surfacewatch: 'Surface Intelligence' })[code] ?? code,
  subNameOf: (code: string) =>
    ({ certpulse: 'SSL Certificates', waflyzer: 'WAF Status' })[code] ?? code,
}

describe('admin scan labels', () => {
  it('shows the current module and sub-module names, not the old codes', () => {
    expect(moduleLabel({ moduleCode: 'surfacewatch', subModuleCode: 'certpulse' }, names)).toBe(
      'Surface Intelligence / SSL Certificates',
    )
    expect(moduleLabel({ moduleCode: 'surfacewatch', subModuleCode: null }, names)).toBe(
      'Surface Intelligence',
    )
  })

  it('names scan steps in plain words', () => {
    expect(stepLabel('waflyzer', names.subNameOf)).toBe('WAF Status')
    expect(stepLabel('discover:crt.sh', names.subNameOf)).toBe('Discovery · crt.sh')
    expect(stepLabel('resolve', names.subNameOf)).toBe('DNS resolution')
  })
})
