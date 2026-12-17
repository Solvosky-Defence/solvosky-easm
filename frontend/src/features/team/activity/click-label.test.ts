import { afterEach, describe, expect, it } from 'vitest'
import { clickedControl, controlLabel } from './click-label'

function html(markup: string): HTMLElement {
  document.body.innerHTML = markup
  return document.body
}

afterEach(() => {
  document.body.innerHTML = ''
})

describe('click labels', () => {
  it('finds the control behind an icon or text inside it', () => {
    html('<button id="b" aria-label="Export CSV"><svg><path id="icon"/></svg></button>')
    const control = clickedControl(document.getElementById('icon'))
    expect(control?.id).toBe('b')
    expect(controlLabel(control!)).toBe('Export CSV')
  })

  it('uses the visible text, collapsed and cut to 100 characters', () => {
    html(`<a href="/app/findings" id="a">  Open
      findings  </a><button id="long">${'x'.repeat(150)}</button>`)
    expect(controlLabel(document.getElementById('a')!)).toBe('Open findings')
    expect(controlLabel(document.getElementById('long')!)).toHaveLength(100)
  })

  it('labels a check box with its text and state, never a typed value', () => {
    html(
      '<label><input id="c" type="checkbox" checked /> Ravi</label><input id="t" type="text" value="secret" />',
    )
    expect(controlLabel(document.getElementById('c')!)).toBe('Ravi (on)')
    expect(clickedControl(document.getElementById('t'))).toBeNull()
  })

  it('ignores plain text, empty space and anything marked data-track="off"', () => {
    html('<p id="p">Hello</p><div data-track="off"><button id="hidden">Reveal</button></div>')
    expect(clickedControl(document.getElementById('p'))).toBeNull()
    expect(clickedControl(document.getElementById('hidden'))).toBeNull()
    expect(clickedControl(null)).toBeNull()
  })
})
