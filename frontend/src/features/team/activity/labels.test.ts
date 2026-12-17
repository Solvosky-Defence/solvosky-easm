import { describe, expect, it } from 'vitest'
import { activityQuery } from './api'
import { actionLabel, CATEGORY_LABELS, labelOf } from './labels'
import { isTrackablePath, pageTitle } from './page-titles'

describe('activity log words', () => {
  it('names known actions and turns unknown codes into plain words', () => {
    expect(actionLabel('auth.signed-in')).toBe('Signed in')
    expect(actionLabel('page.viewed')).toBe('Page viewed')
    expect(actionLabel('ui.clicked')).toBe('Clicked')
    expect(actionLabel('finding.status-changed')).toBe('Finding status changed')
    expect(actionLabel('user.something-new')).toBe('Something new')
    expect(labelOf(CATEGORY_LABELS, 'report')).toBe('Exports')
    expect(labelOf(CATEGORY_LABELS, null)).toBe('—')
  })

  it('titles workspace pages by path, or by their heading', () => {
    expect(pageTitle('/app')).toBe('Dashboard')
    expect(pageTitle('/app/ops/watch-list/123')).toBe('Asset details')
    expect(pageTitle('/app/m/surface/open-ports', '  Open   Ports ')).toBe('Open Ports')
    expect(pageTitle('/app/m/x', null)).toBe('Workspace page')
  })

  it('tracks workspace paths only', () => {
    expect(isTrackablePath('/app/findings')).toBe(true)
    expect(isTrackablePath('/admin/organizations')).toBe(false)
    expect(isTrackablePath('/app/../admin')).toBe(false)
    expect(isTrackablePath('/app/a b')).toBe(false)
  })

  it('sends people as repeated parameters and leaves empty filters out', () => {
    const query = activityQuery({ page: 1, actor: ['u1', 'u2'], category: '', search: 'rdp' })
    expect(query.toString()).toBe('page=1&actor=u1&actor=u2&search=rdp')
  })
})
