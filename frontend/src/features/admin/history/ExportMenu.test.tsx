import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ExportMenu } from './ExportMenu'

const download = vi.fn()
vi.mock('./download', () => ({ downloadReport: (...args: unknown[]) => download(...args) }))

afterEach(() => {
  cleanup()
  download.mockReset()
})

describe('ExportMenu', () => {
  it('downloads CSV or PDF with the table filters', async () => {
    download.mockResolvedValue(undefined)
    render(<ExportMenu url="/admin/scans/export" params={{ organizationId: 'o1', from: 'x' }} />)

    fireEvent.click(screen.getByRole('button', { name: 'Export PDF' }))
    await waitFor(() =>
      expect(download).toHaveBeenCalledWith(
        '/admin/scans/export',
        { organizationId: 'o1', from: 'x' },
        'pdf',
      ),
    )

    fireEvent.click(screen.getByRole('button', { name: 'Export CSV' }))
    await waitFor(() =>
      expect(download).toHaveBeenLastCalledWith('/admin/scans/export', expect.anything(), 'csv'),
    )
  })

  it('shows a message when the export fails', async () => {
    download.mockRejectedValue(new Error('boom'))
    render(<ExportMenu url="/admin/activity/export" params={{}} />)

    fireEvent.click(screen.getByRole('button', { name: 'Export CSV' }))
    expect(await screen.findByRole('alert')).toBeTruthy()
    expect((screen.getByRole('button', { name: 'Export CSV' }) as HTMLButtonElement).disabled).toBe(
      false,
    )
  })
})
