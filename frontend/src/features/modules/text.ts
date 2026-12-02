/** Cell value as display text: arrays joined, empty values as an em dash. Never HTML. */
export function asText(value: unknown): string {
  if (Array.isArray(value)) return value.join(', ')
  if (value === undefined || value === null || value === '') return '—'
  return String(value)
}

/** A plain host name (letters, digits, hyphens, dots; punycode allowed) – nothing that could become a script URL. */
const HOST_NAME =
  /^(?=.{1,253}$)(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+(?:[a-z]{2,63}|xn--[a-z0-9-]{1,59})$/i

/**
 * Link to open a discovered domain or subdomain in a new tab, or null when the value is not a plain host name.
 * Always HTTPS; the site is opened without a referrer or a handle back to this page.
 */
export function hostLink(value: string): string | null {
  const host = value.trim().toLowerCase()
  return HOST_NAME.test(host) ? `https://${host}/` : null
}
