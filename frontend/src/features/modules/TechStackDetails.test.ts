import { describe, expect, it } from 'vitest'
import { evidenceLabel, lifecycleLabel, readTechRows } from './TechStackDetails'

describe('readTechRows', () => {
  it('reads the technology list', () => {
    const rows = readTechRows({
      technologies: [
        {
          name: 'jQuery',
          category: 'JavaScript library',
          version: '1.11.1',
          lifecycle: 'Outdated',
          tone: 'warn',
          evidence: 'page HTML',
        },
        {
          name: 'Nginx',
          category: 'Web server',
          version: null,
          lifecycle: 'Version hidden',
          tone: 'neutral',
          evidence: 'Server header',
        },
        { category: 'no name – dropped' },
      ],
    })
    expect(rows).toEqual([
      {
        name: 'jQuery',
        category: 'JavaScript library',
        version: '1.11.1',
        lifecycle: 'Outdated',
        evidence: 'page HTML',
      },
      {
        name: 'Nginx',
        category: 'Web server',
        version: null,
        lifecycle: 'Version hidden',
        evidence: 'Server header',
      },
    ])
  })

  it('falls back to the evidence cards of rows scanned before the list', () => {
    const rows = readTechRows({
      checks: [
        { name: 'Web response', status: 'HTTP 200', lines: [] },
        {
          name: 'ASP.NET 4.0.30319',
          status: 'End-of-life',
          lines: ['Category: Framework', 'Found in: X-AspNet-Version header'],
        },
        {
          name: 'Bootstrap',
          status: 'Detected',
          lines: ['Category: UI framework', 'Found in: page HTML'],
        },
      ],
    })
    expect(rows).toEqual([
      {
        name: 'ASP.NET',
        category: 'Framework',
        version: '4.0.30319',
        lifecycle: 'End-of-life',
        evidence: 'X-AspNet-Version header',
      },
      {
        name: 'Bootstrap',
        category: 'UI framework',
        version: null,
        lifecycle: 'Detected',
        evidence: 'page HTML',
      },
    ])
  })

  it('labels lifecycle and evidence', () => {
    expect(lifecycleLabel('Version hidden')).toBe('Not verifiable')
    expect(lifecycleLabel('Outdated')).toBe('Outdated')
    expect(evidenceLabel('Server header')).toBe('HTTP Header')
    expect(evidenceLabel('implied by WordPress')).toBe('Implied by WordPress')
  })
})
