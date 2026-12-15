import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { Bug, Package } from 'lucide-react'
import { MemoryRouter } from 'react-router'
import { afterEach, describe, expect, it } from 'vitest'
import { NavGroup, SidebarShell, SubNavLink } from './Sidebar'

afterEach(() => {
  cleanup()
  window.localStorage.clear()
})

describe('Sidebar names', () => {
  it('shows long module and sub-module names in full, wrapping instead of cutting them off', () => {
    render(
      <MemoryRouter>
        <ul>
          <NavGroup
            label="Vulnerability Radar"
            icon={Bug}
            open
            active={false}
            onToggle={() => undefined}
          >
            <SubNavLink
              to="/app/m/vulnintel/library-scanner"
              label="Vulnerable Libraries"
              icon={Package}
            />
          </NavGroup>
        </ul>
      </MemoryRouter>,
    )

    for (const name of ['Vulnerability Radar', 'Vulnerable Libraries']) {
      const label = screen.getByText(name)
      expect(label.className).not.toContain('truncate')
      expect(label.className).toContain('break-words')
    }
  })
})

describe('Sidebar collapse', () => {
  it('collapses with the « button and opens again by clicking the logo, with no button at the bottom', () => {
    render(
      <MemoryRouter>
        <SidebarShell footer="Authorised use only">
          <ul>
            <NavGroup
              label="Asset Radar"
              icon={Bug}
              open={false}
              active={false}
              onToggle={() => undefined}
            >
              <li />
            </NavGroup>
          </ul>
        </SidebarShell>
      </MemoryRouter>,
    )

    fireEvent.click(screen.getByRole('button', { name: 'Collapse sidebar' }))

    // Collapsed: only the logo opens the menu; the old » button at the bottom is gone.
    expect(screen.queryByRole('button', { name: 'Collapse sidebar' })).toBeNull()
    expect(screen.getAllByRole('button', { name: 'Expand sidebar' })).toHaveLength(1)
    expect(screen.queryByText('Authorised use only')).toBeNull()

    fireEvent.click(screen.getByRole('button', { name: 'Expand sidebar' }))

    expect(screen.getByRole('button', { name: 'Collapse sidebar' })).toBeTruthy()
    expect(screen.getByText('Asset Radar')).toBeTruthy()
  })
})
