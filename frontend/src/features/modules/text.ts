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

/**
 * The real login page of an admin portal row: the scanner's "login" address, else built from the domain and the
 * path ("/wp-admin/", ":2083/"). Only http/https on a plain host name (optional port); null otherwise.
 */
export function portalLink(row: Record<string, unknown>): string | null {
  const safe = (value: string): string | null => {
    try {
      const url = new URL(value)
      if (url.protocol !== 'https:' && url.protocol !== 'http:') return null
      if (url.username || url.password || !HOST_NAME.test(url.hostname)) return null
      return url.href
    } catch {
      return null
    }
  }
  if (typeof row.login === 'string' && /^https?:\/\//i.test(row.login)) return safe(row.login)
  const domain = typeof row.domain === 'string' ? row.domain.trim().toLowerCase() : ''
  const path = typeof row.path === 'string' ? row.path.split(' ')[0] : ''
  if (!HOST_NAME.test(domain)) return null
  if (/^:\d{2,5}\//.test(path)) return safe(`https://${domain}${path}`)
  if (path.startsWith('/') && !path.startsWith('//')) return safe(`https://${domain}${path}`)
  return null
}

/** Evidence lines whose address may be opened: the real login address of an admin portal. */
const LINK_LINE = /^(Login address): (https?:\/\/\S+)$/

/**
 * Splits an evidence line such as "Login address: https://host:2083/" into its label and a safe link, or null.
 * Only http/https, a plain host name (no user name, no IP tricks) and an optional port are accepted.
 */
export function evidenceLink(line: string): { label: string; url: string } | null {
  const match = LINK_LINE.exec(line.trim())
  if (!match) return null
  let url: URL
  try {
    url = new URL(match[2])
  } catch {
    return null
  }
  if (url.protocol !== 'https:' && url.protocol !== 'http:') return null
  if (url.username || url.password || !HOST_NAME.test(url.hostname)) return null
  return { label: match[1], url: url.href }
}
