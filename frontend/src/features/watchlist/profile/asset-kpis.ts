import type { WatchListSummary } from '../api'
import { isNameType } from '../format'
import type { WatchListTrends } from '../kpi/api'
import type { Kpi } from '../kpi/kpi-data'
import type { AssetProfile } from './api'

/** A card of the asset page and the tab it opens when clicked. */
export interface AssetKpi extends Kpi {
  tab?: string
}

const pct = (part: number, whole: number) =>
  whole > 0 ? Math.min(100, Math.round((part / whole) * 100)) : 0
const n = (value: number) => value.toLocaleString('en-IN')

/**
 * Cards of one asset's Overview (pure, unit-tested). Gauges compare the asset with the whole organisation where that
 * says most (its share of all subdomains, IPs and alerts), or show how much of it is online or urgent.
 */
export function buildAssetKpis(
  profile: AssetProfile,
  trends: WatchListTrends | undefined,
  org: WatchListSummary | undefined,
): AssetKpi[] {
  const item = profile.identifier
  const alerts = item.openAlerts ?? { critical: 0, high: 0, medium: 0, low: 0, total: 0 }
  const urgent = alerts.critical + alerts.high
  const findings: AssetKpi = {
    key: 'findings',
    label: 'Findings',
    value: alerts.total,
    percent: pct(urgent, alerts.total),
    ringLabel: 'urgent',
    detail:
      urgent > 0 ? `${n(urgent)} critical or high need attention` : 'No critical or high alerts',
    series: trends?.openAlerts ?? [],
    color: urgent > 0 ? 'var(--critical)' : 'var(--emerald)',
    action: { kind: 'none' },
    tab: 'findings',
  }

  if (!isNameType(item.type)) {
    return [
      findings,
      {
        key: 'share',
        label: 'Share of all alerts',
        value: alerts.total,
        percent: pct(alerts.total, org?.openAlerts.total ?? 0),
        ringLabel: 'of all',
        detail: `${n(alerts.total)} of ${n(org?.openAlerts.total ?? 0)} open alerts in your organisation`,
        series: trends?.openAlerts ?? [],
        color: 'var(--high)',
        action: { kind: 'none' },
      },
      {
        key: 'checks',
        label: 'Checks with alerts',
        value: profile.alertsByCheck.length,
        percent: pct(urgent, Math.max(alerts.total, 1)),
        ringLabel: 'urgent',
        detail:
          profile.alertsByCheck.length > 0
            ? `Most: ${profile.alertsByCheck[0]!.subModuleCode} (${n(profile.alertsByCheck[0]!.count)})`
            : 'No check has open alerts',
        series: trends?.urgentAlerts ?? [],
        color: 'var(--violet)',
        action: { kind: 'none' },
        tab: 'findings',
      },
    ]
  }

  const subdomains = item.subdomains ?? 0
  const addresses = item.addresses ?? 0
  const hosts = subdomains + 1
  return [
    {
      key: 'subdomains',
      label: 'Subdomains',
      value: subdomains,
      percent: pct(subdomains, org?.subdomains ?? 0),
      ringLabel: 'of all',
      detail: `${n(trends?.newSubdomains.reduce((a, b) => a + b, 0) ?? 0)} new in the chosen range`,
      series: trends?.subdomains ?? [],
      color: 'var(--cyan)',
      action: { kind: 'none' },
      tab: 'subdomains',
    },
    {
      key: 'addresses',
      label: 'IP Addresses',
      value: addresses,
      percent: pct(addresses, org?.addresses ?? 0),
      ringLabel: 'of all',
      detail: 'Public addresses of its live hosts',
      series: trends?.addresses ?? [],
      color: 'var(--info)',
      action: { kind: 'none' },
      tab: 'addresses',
    },
    {
      key: 'web',
      label: 'Live websites',
      value: profile.webHosts,
      percent: pct(profile.webHosts, hosts),
      ringLabel: 'online',
      detail: `${n(profile.webHosts)} of ${n(hosts)} hosts answer on the web`,
      series: [],
      color: 'var(--emerald)',
      action: { kind: 'none' },
      tab: 'web',
    },
    findings,
  ]
}
