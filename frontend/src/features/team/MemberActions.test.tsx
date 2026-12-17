import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { TeamMember } from '../workspace/team-api'
import { MemberActions } from './MemberActions'

afterEach(cleanup)

const analyst = (overrides: Partial<TeamMember> = {}): TeamMember => ({
  id: 'a-1',
  name: 'Uttam',
  email: 'uttam@example.com',
  role: 'Analyst',
  status: 'Active',
  invitationCount: 1,
  mfaEnabled: true,
  createdAt: '2026-12-17T06:00:00Z',
  isSelf: false,
  canManage: true,
  ...overrides,
})

function renderMenu(member: TeamMember) {
  const handlers = {
    onRename: vi.fn(),
    onSuspend: vi.fn(),
    onReactivate: vi.fn(),
    onResend: vi.fn(),
  }
  render(<MemberActions member={member} {...handlers} />)
  return handlers
}

const open = (name = 'Uttam') =>
  fireEvent.click(screen.getByRole('button', { name: `Actions for ${name}` }))

describe('MemberActions', () => {
  it('lists Rename, Resend invitation and Suspend, drawn above the page', () => {
    renderMenu(analyst())
    open()
    const menu = screen.getByRole('menu')
    expect(menu.parentElement).toBe(document.body)
    expect(screen.getAllByRole('menuitem').map((i) => i.textContent)).toEqual([
      'Rename',
      'Resend invitationAlready signed in and set up',
      'Suspend',
    ])
  })

  it('greys out Resend invitation for an active Analyst', () => {
    const h = renderMenu(analyst())
    open()
    const resend = screen.getByRole('menuitem', { name: /Resend invitation/ }) as HTMLButtonElement
    expect(resend.disabled).toBe(true)
    fireEvent.click(resend)
    expect(h.onResend).not.toHaveBeenCalled()
  })

  it('resends for a pending invitation and closes the menu', () => {
    const h = renderMenu(analyst({ status: 'PendingInvitation' }))
    open()
    fireEvent.click(screen.getByRole('menuitem', { name: 'Resend invitation' }))
    expect(h.onResend).toHaveBeenCalledOnce()
    expect(screen.queryByRole('menu')).toBeNull()
  })

  it('renames and suspends', () => {
    const h = renderMenu(analyst())
    open()
    fireEvent.click(screen.getByRole('menuitem', { name: 'Rename' }))
    expect(h.onRename).toHaveBeenCalledOnce()
    open()
    fireEvent.click(screen.getByRole('menuitem', { name: 'Suspend' }))
    expect(h.onSuspend).toHaveBeenCalledOnce()
  })

  it('offers Reactivate instead of Suspend for a suspended Analyst', () => {
    const h = renderMenu(analyst({ status: 'Disabled' }))
    open()
    expect(screen.queryByRole('menuitem', { name: 'Suspend' })).toBeNull()
    fireEvent.click(screen.getByRole('menuitem', { name: 'Reactivate' }))
    expect(h.onReactivate).toHaveBeenCalledOnce()
  })

  it('closes on Esc and on an outside click', () => {
    renderMenu(analyst())
    open()
    fireEvent.keyDown(document, { key: 'Escape' })
    expect(screen.queryByRole('menu')).toBeNull()
    open()
    fireEvent.mouseDown(document.body)
    expect(screen.queryByRole('menu')).toBeNull()
  })

  it('has no menu for the own account or an Org Admin', () => {
    renderMenu(analyst({ canManage: false, isSelf: true }))
    expect(screen.getByText('Your account')).toBeTruthy()
    expect(screen.queryByRole('button')).toBeNull()
    cleanup()
    renderMenu(analyst({ canManage: false, role: 'OrgAdmin' }))
    expect(screen.getByText('Managed by SolvoSky')).toBeTruthy()
  })
})
