/**
 * Module pages that moved when the modules were regrouped (InfraSight merged into Asset Radar, Admin Portal moved to
 * Surface Intelligence; Security Headers became App Misconfiguration). Old links and bookmarks go to the new page; the codes in the address stay the same.
 */
const MOVED: Record<string, string> = {
  'infrasight/tech-stack': 'assetscope/tech-stack',
  'infrasight/historic-ip': 'assetscope/historic-ip',
  'infrasight/': 'assetscope/tech-stack',
  'vulnintel/admin-portal': 'surfacewatch/admin-portal',
  'surfacewatch/header-health': 'vulnintel/app-misconfig',
}

/** The new address of a moved module page (/app/m/…), or null when the page did not move. */
export function movedPage(
  moduleKey: string | undefined,
  subKey: string | undefined,
): string | null {
  if (!moduleKey) return null
  const target = MOVED[`${moduleKey.toLowerCase()}/${(subKey ?? '').toLowerCase()}`]
  return target ? `/app/m/${target}` : null
}
