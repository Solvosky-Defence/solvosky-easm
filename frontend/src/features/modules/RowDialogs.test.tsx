import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, beforeAll, describe, expect, it, vi } from 'vitest'
import {
  COMMENT_MAX_LENGTH,
  CommentsDialog,
  RevealDialog,
  TakedownDialog,
  TextDialog,
} from './RowDialogs'
import type { ResultRow, RowActivity } from './types'

// jsdom has no <dialog> modal support yet.
beforeAll(() => {
  if (typeof HTMLDialogElement.prototype.showModal !== 'function') {
    HTMLDialogElement.prototype.showModal = function showModal(this: HTMLDialogElement) {
      this.setAttribute('open', '')
    }
    HTMLDialogElement.prototype.close = function close(this: HTMLDialogElement) {
      this.removeAttribute('open')
    }
  }
})

const row: ResultRow = {
  id: 'PORT-1001',
  severity: 'critical',
  status: 'Open',
  asset: '203.0.113.10',
}

const history: RowActivity[] = [
  { at: '30 Nov 2026, 10:00', kind: 'status', text: 'Status changed from Open to Fixed' },
  { at: '30 Nov 2026, 10:05', kind: 'comment', text: '<b>checked</b> with the network team' },
]

describe('CommentsDialog', () => {
  afterEach(() => cleanup())

  it('lists history newest first, as text', () => {
    render(
      <CommentsDialog
        row={row}
        subject="203.0.113.10"
        activity={history}
        readOnly={false}
        onAdd={vi.fn()}
        onClose={vi.fn()}
      />,
    )

    fireEvent.click(screen.getByRole('tab', { name: /history & past comments/i }))
    const items = screen.getAllByRole('listitem')
    expect(items[0]!.textContent).toContain('<b>checked</b> with the network team')
    expect(items[1]!.textContent).toContain('Status changed from Open to Fixed')
    expect(document.querySelector('li b')).toBeNull()
    expect(screen.getByText('PORT-1001 · 203.0.113.10')).toBeTruthy()
  })

  it('adds a trimmed comment and rejects empty ones', () => {
    const onAdd = vi.fn()
    render(
      <CommentsDialog
        row={row}
        subject="x"
        activity={[]}
        readOnly={false}
        onAdd={onAdd}
        onClose={vi.fn()}
      />,
    )

    fireEvent.click(screen.getByRole('button', { name: 'Submit Comment' }))
    expect(onAdd).not.toHaveBeenCalled()
    expect(screen.getByRole('alert').textContent).toMatch(/write a comment/i)

    fireEvent.change(screen.getByRole('textbox', { name: /add comment/i }), {
      target: { value: '  Port closed on firewall  ' },
    })
    fireEvent.click(screen.getByRole('button', { name: 'Submit Comment' }))
    expect(onAdd).toHaveBeenCalledWith('Port closed on firewall')
  })

  it('limits comment length', () => {
    render(
      <CommentsDialog
        row={row}
        subject="x"
        activity={[]}
        readOnly={false}
        onAdd={vi.fn()}
        onClose={vi.fn()}
      />,
    )
    expect(screen.getByRole('textbox', { name: /add comment/i }).getAttribute('maxlength')).toBe(
      String(COMMENT_MAX_LENGTH),
    )
  })

  it('is read-only without live results', () => {
    render(
      <CommentsDialog
        row={row}
        subject="x"
        activity={[]}
        readOnly
        onAdd={vi.fn()}
        onClose={vi.fn()}
      />,
    )

    expect(
      (screen.getByRole('textbox', { name: /add comment/i, hidden: true }) as HTMLTextAreaElement)
        .disabled,
    ).toBe(true)
    expect(screen.queryByRole('button', { name: 'Submit Comment', hidden: true })).toBeNull()
    // Read-only opens on the history; the Add tab cannot be chosen.
    expect(screen.getByRole('tab', { name: /history/i }).getAttribute('aria-selected')).toBe('true')
    expect((screen.getByRole('tab', { name: /add comment/i }) as HTMLButtonElement).disabled).toBe(
      true,
    )
  })
})

describe('CommentsDialog saving', () => {
  afterEach(() => cleanup())

  it('opens the history after saving and keeps the text when saving fails', async () => {
    const onAdd = vi
      .fn()
      .mockRejectedValueOnce(new Error('No permission'))
      .mockResolvedValueOnce(undefined)
    render(
      <CommentsDialog
        row={row}
        subject="x"
        activity={history}
        readOnly={false}
        onAdd={onAdd}
        onClose={vi.fn()}
      />,
    )
    const box = screen.getByRole('textbox', { name: /add comment/i }) as HTMLTextAreaElement
    fireEvent.change(box, { target: { value: 'Checked with the team' } })

    fireEvent.click(screen.getByRole('button', { name: 'Submit Comment' }))
    expect((await screen.findByRole('alert')).textContent).toBe('No permission')
    expect(box.value).toBe('Checked with the team')

    fireEvent.keyDown(box, { key: 'Enter', ctrlKey: true })
    expect(await screen.findByRole('status')).toBeTruthy()
    expect(screen.getByRole('tab', { name: /history/i }).getAttribute('aria-selected')).toBe('true')
    expect(onAdd).toHaveBeenCalledTimes(2)
  })
})

describe('other row dialogs', () => {
  afterEach(() => cleanup())

  it('TakedownDialog sends the trimmed note', () => {
    const onConfirm = vi.fn()
    render(
      <TakedownDialog
        row={row}
        subject="login-example.com"
        onConfirm={onConfirm}
        onClose={vi.fn()}
      />,
    )

    fireEvent.change(screen.getByRole('textbox'), { target: { value: ' urgent ' } })
    fireEvent.click(screen.getByRole('button', { name: 'Send takedown request' }))
    expect(onConfirm).toHaveBeenCalledWith('urgent')
    expect(screen.getByText(/Power of Attorney/)).toBeTruthy()
  })

  it('TextDialog shows the full text as text', () => {
    render(
      <TextDialog title="Impact" text={'<script>alert(1)</script> long text'} onClose={vi.fn()} />,
    )
    expect(screen.getByText('<script>alert(1)</script> long text')).toBeTruthy()
    expect(document.querySelector('dialog script')).toBeNull()
  })

  it('RevealDialog never shows the value and explains the permission and audit', () => {
    render(
      <RevealDialog row={{ ...row, secret: 'pass hash: ••••' }} field="secret" onClose={vi.fn()} />,
    )
    expect(screen.getByText(/Reveal sensitive data/)).toBeTruthy()
    expect(screen.getByText(/audit log/)).toBeTruthy()
    expect(document.body.textContent).not.toContain('pass hash')
  })
})
