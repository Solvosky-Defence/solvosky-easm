import { cleanup, render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { AssetProfile, WebSecurity } from '../api'
import { WebSecurityTab } from '../WebSecurityTab'

const state: { data?: WebSecurity; error?: Error } = {}

vi.mock('../api', () => ({
  useAssetWebSecurity: () => ({
    data: state.data,
    isLoading: false,
    error: state.error ?? null,
    refetch: vi.fn(),
  }),
}))

vi.mock('../../../catalog/api', () => ({
  useModuleRegistry: () => ({
    data: [
      {
        code: 'surfacewatch',
        name: 'Surface Intelligence',
        routeKey: 'surface-intelligence',
        subModules: [{ code: 'admin-portal', name: 'Admin Exposure', routeKey: 'admin-exposure' }],
      },
    ],
  }),
}))

const profile = { identifier: { id: 'id-1' } } as AssetProfile

function renderTab() {
  render(
    <MemoryRouter>
      <WebSecurityTab profile={profile} />
    </MemoryRouter>,
  )
}

describe('WebSecurityTab', () => {
  afterEach(() => {
    cleanup()
    state.data = undefined
    state.error = undefined
  })

  it('shows the six checks with links to Surface Intelligence', () => {
    state.data = {
      certificate: {
        state: 'Valid',
        issuer: 'R11',
        expiresAt: null,
        daysRemaining: 71,
        protection: null,
      },
      firewall: { state: 'Detected', vendor: 'Cloudflare', blocking: 'Blocking' },
      headers: { checked: true, grade: 'A', missing: [], weak: [] },
      https: { state: 'Enabled', httpsStatus: 200, redirect: true },
      availability: { state: 'Reachable', httpStatus: 200, httpsStatus: 200, checkedAt: null },
      admin: { total: 2, open: 2, portals: ['phpMyAdmin'] },
    }
    renderTab()

    for (const title of [
      'SSL/TLS Certificate',
      'Web Application Firewall',
      'Security Headers',
      'HTTPS Security',
      'Website Availability',
      'Exposed Admin',
    ]) {
      expect(screen.getByRole('region', { name: title })).toBeTruthy()
    }
    expect(screen.getByRole('region', { name: 'Exposed Admin' }).textContent).toContain(
      '2 Detected',
    )
    expect(
      screen.getByRole('meter', { name: 'Security Headers level' }).getAttribute('aria-valuenow'),
    ).toBe('90')
    expect(
      screen.getByRole('link', { name: /View details in Admin Exposure/ }).getAttribute('href'),
    ).toBe('/app/m/surface-intelligence/admin-exposure')
    expect(
      screen.getByRole('link', { name: /Detailed assessment available in Surface Intelligence/ }),
    ).toBeTruthy()
  })

  it('offers a retry when the checks could not be loaded', () => {
    state.error = new Error('boom')
    renderTab()
    expect(screen.getByRole('alert')).toBeTruthy()
  })
})
