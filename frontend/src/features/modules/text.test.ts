import { describe, expect, it } from 'vitest'
import { evidenceLink, portalLink } from './text'

describe('evidenceLink', () => {
  it('links the real login address of a portal', () => {
    expect(evidenceLink('Login address: https://ftp.example.com:2083/')).toEqual({
      label: 'Login address',
      url: 'https://ftp.example.com:2083/',
    })
  })

  it('never links unsafe or other lines', () => {
    expect(evidenceLink('Address: https://www.example.com/')).toBeNull()
    expect(evidenceLink('Login address: javascript:alert(1)')).toBeNull()
    expect(evidenceLink('Login address: https://user:pw@www.example.com/')).toBeNull()
    expect(evidenceLink('Login address: https://localhost:2083/')).toBeNull()
  })
})

describe('portalLink', () => {
  it('opens the real login page, or builds it from the domain and path', () => {
    expect(portalLink({ login: 'https://ftp.example.com:2083/', path: '/cpanel → :2083' })).toBe(
      'https://ftp.example.com:2083/',
    )
    expect(portalLink({ domain: 'www.example.com', path: '/wp-admin/' })).toBe(
      'https://www.example.com/wp-admin/',
    )
    expect(portalLink({ domain: 'www.example.com', path: ':2083/' })).toBe(
      'https://www.example.com:2083/',
    )
  })

  it('never links unsafe values', () => {
    expect(portalLink({ login: 'javascript:alert(1)', domain: 'x', path: 'y' })).toBeNull()
    expect(portalLink({ domain: 'localhost', path: '/admin/' })).toBeNull()
    expect(portalLink({ domain: 'www.example.com', path: '//evil.example.net/' })).toBeNull()
  })
})
