import { locationText, networkText } from '../format'
import type { AssetProfile } from './api'
import type { Fact } from './rules'

const PLATFORMS: Record<string, string> = {
  'facebook.com': 'Facebook',
  'instagram.com': 'Instagram',
  'x.com': 'X (Twitter)',
  'twitter.com': 'X (Twitter)',
  'linkedin.com': 'LinkedIn',
  'youtube.com': 'YouTube',
  't.me': 'Telegram',
  'threads.net': 'Threads',
}

function parseUrl(value: string): URL | null {
  try {
    return new URL(value)
  } catch {
    return null
  }
}

/** Platform and handle of a social profile URL ("https://x.com/bank" → X (Twitter), @bank). */
export function socialProfile(value: string): { platform: string; username: string } {
  const url = parseUrl(value)
  if (!url) return { platform: 'Unknown', username: '—' }
  const host = url.hostname.toLowerCase().replace(/^(www|m)\./, '')
  const platform = PLATFORMS[host] ?? host
  const first = url.pathname.split('/').filter(Boolean)
  const handle =
    first[0] === 'in' || first[0] === 'company' || first[0] === 'c' ? first[1] : first[0]
  return { platform, username: handle ? `@${handle.replace(/^@/, '')}` : '—' }
}

/** Store and app id of an app URL (Google Play ?id=…, App Store …/id123). */
export function appInfo(value: string): { store: string; appId: string } {
  const url = parseUrl(value)
  if (!url) return { store: 'Unknown', appId: '—' }
  if (url.hostname.endsWith('play.google.com')) {
    return { store: 'Google Play', appId: url.searchParams.get('id') ?? '—' }
  }
  if (url.hostname.endsWith('apps.apple.com')) {
    return { store: 'App Store', appId: /\/id(\d+)/.exec(url.pathname)?.[1] ?? '—' }
  }
  return { store: url.hostname, appId: '—' }
}

/** Card network from the leading digits of a BIN (public IIN ranges); bank details need a BIN database. */
export function cardNetwork(bin: string): string {
  const digits = bin.replace(/\D/g, '')
  const two = Number(digits.slice(0, 2))
  const four = Number(digits.slice(0, 4))
  if (digits.startsWith('4')) return 'Visa'
  if ((two >= 51 && two <= 55) || (four >= 2221 && four <= 2720)) return 'Mastercard'
  if (two === 34 || two === 37) return 'American Express'
  if (
    digits.startsWith('60') ||
    digits.startsWith('65') ||
    digits.startsWith('81') ||
    digits.startsWith('82') ||
    digits.startsWith('508')
  )
    return 'RuPay'
  if (two === 35) return 'JCB'
  if (two === 36 || two === 38 || two === 30) return 'Diners Club'
  return 'Unknown'
}

/** Overview and details facts for one identifier type. */
export function typeFacts(profile: AssetProfile): Fact[] {
  const { identifier: item, location, host } = profile
  switch (item.type) {
    case 'ip-address':
      return [
        { label: 'IP address', value: item.value },
        { label: 'Version', value: item.value.includes(':') ? 'IPv6' : 'IPv4' },
        { label: 'ASN and network', value: networkText(location?.asn, location?.network) },
        { label: 'Location', value: locationText(location?.city, location?.country) },
        {
          label: 'Seen by the scans',
          value: host ? 'Yes' : 'Not yet',
          tone: host ? 'good' : 'muted',
        },
      ]
    case 'bin-number':
      return [
        { label: 'BIN', value: item.value },
        { label: 'Length', value: `${item.value.replace(/\D/g, '').length} digits` },
        { label: 'Card network', value: cardNetwork(item.value) },
        { label: 'Bank name and country', value: 'Not available', tone: 'muted' },
        {
          label: 'Card data',
          value: 'Full card numbers and CVV are never stored or shown',
          tone: 'good',
        },
      ]
    case 'social-media-url': {
      const profileInfo = socialProfile(item.value)
      return [
        { label: 'Platform', value: profileInfo.platform },
        { label: 'Username', value: profileInfo.username },
        { label: 'Profile URL', value: item.value },
        { label: 'Verification', value: 'Not checked yet', tone: 'muted' },
      ]
    }
    case 'android-app-url':
    case 'ios-app-url': {
      const app = appInfo(item.value)
      return [
        { label: 'Store', value: app.store },
        { label: 'App ID', value: app.appId },
        { label: 'App URL', value: item.value },
      ]
    }
    case 'vip-email':
      return [
        { label: 'Email address', value: item.value },
        { label: 'Mail domain', value: item.value.split('@')[1] ?? '—' },
      ]
    default:
      return [
        { label: item.typeName, value: item.value },
        { label: 'Asset source', value: 'Added by SolvoSky support' },
      ]
  }
}
