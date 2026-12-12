import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it } from 'vitest'
import { ScanQueueStatus } from './ScanQueueStatus'

afterEach(cleanup)

describe('ScanQueueStatus', () => {
  it('shows the scan line on a chip and explains it in a panel', () => {
    render(
      <ScanQueueStatus status={{ enabled: true, dailyManualLimit: 10, queued: 4, running: 2 }} />,
    )

    const chip = screen.getByRole('button', { name: /Scans are running/ })
    expect(chip.textContent).toContain('2 running · 4 waiting')
    expect(screen.queryByRole('dialog')).toBeNull()

    fireEvent.click(chip)
    const panel = screen.getByRole('dialog')
    expect(panel.textContent).toContain('waiting in line')
    expect(panel.textContent).toContain('10 per module per day')
  })

  it('closes the panel with Esc', () => {
    render(
      <ScanQueueStatus status={{ enabled: true, dailyManualLimit: 10, queued: 0, running: 0 }} />,
    )
    fireEvent.click(screen.getByRole('button', { name: /All scans are done/ }))
    fireEvent.keyDown(document, { key: 'Escape' })
    expect(screen.queryByRole('dialog')).toBeNull()
  })
})
