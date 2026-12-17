/** Title of a workspace page for the activity log, from its path (the module pages use their heading). */
const TITLES: [RegExp, string][] = [
  [/^\/app\/?$/, 'Dashboard'],
  [/^\/app\/findings\/?$/, 'Findings'],
  [/^\/app\/ops\/users\/?$/, 'Users'],
  [/^\/app\/ops\/watch-list\/?$/, 'Watchlist'],
  [/^\/app\/ops\/watch-list\/[^/]+\/?$/, 'Asset details'],
  [/^\/app\/ops\/spider-map\/?$/, 'SpiderMap'],
  [/^\/app\/ops\/reports\/?$/, 'Reports'],
  [/^\/app\/ops\/takedowns\/?$/, 'Takedown Requests'],
  [/^\/app\/ops\/power-of-attorney\/?$/, 'Power of Attorney'],
  [/^\/app\/ops\/audit-log\/admin\/?$/, 'Admin Activity'],
  [/^\/app\/ops\/audit-log\/users\/?$/, 'User Activity'],
  [/^\/app\/ops\/settings\/?$/, 'Settings'],
]

export function pageTitle(path: string, heading?: string | null): string {
  const known = TITLES.find(([pattern]) => pattern.test(path))?.[1]
  const fromHeading = heading?.replace(/\s+/g, ' ').trim().slice(0, 100)
  return known ?? (fromHeading || 'Workspace page')
}

/** Paths the API accepts (workspace pages, up to six plain segments, no query string). */
export function isTrackablePath(path: string): boolean {
  return (
    /^\/app(?:\/[A-Za-z0-9._~-]{1,100}){0,6}\/?$/.test(path) &&
    !path.split('/').some((segment) => segment === '.' || segment === '..')
  )
}
