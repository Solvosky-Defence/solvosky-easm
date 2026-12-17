/** Controls whose clicks are recorded: buttons, links, tabs, menu items, options and check boxes. */
const TRACKED =
  'button, a[href], [role="button"], [role="tab"], [role="menuitem"], [role="option"], [role="link"], [role="switch"], summary, input[type="checkbox"], input[type="radio"]'

export const MAX_LABEL_LENGTH = 100

/**
 * The control a click landed on, or null for anything else (text, fields, empty space) and for anything inside
 * an element marked <c>data-track="off"</c>.
 */
export function clickedControl(target: EventTarget | null): Element | null {
  if (!(target instanceof Element)) return null
  const control = target.closest(TRACKED)
  if (!control || control.closest('[data-track="off"]')) return null
  return control
}

const clean = (text: string | null | undefined) =>
  // Control characters out, white space collapsed, at most 100 characters.
  // eslint-disable-next-line no-control-regex
  (text ?? '')
    .replace(/[\u0000-\u001f\u007f]/g, ' ')
    .replace(/\s+/g, ' ')
    .trim()
    .slice(0, MAX_LABEL_LENGTH)

/**
 * What the person saw on the control: its accessible name (aria-label), else its title, else its text. For a check
 * box or radio button, the text of its label. Never a field's value.
 */
export function controlLabel(control: Element): string | null {
  const own = clean(control.getAttribute('aria-label')) || clean(control.getAttribute('title'))
  if (own) return own
  if (control instanceof HTMLInputElement) {
    const label = clean(control.closest('label')?.textContent ?? control.labels?.[0]?.textContent)
    const state = control.checked ? 'on' : 'off'
    return label ? `${label} (${state})` : null
  }
  return clean(control.textContent) || null
}
