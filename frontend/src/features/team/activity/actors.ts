import type { ActivityActor, ActivityScope } from './api'

/** People offered in the People filter: Analysts on User Activity, everyone else on Admin Activity. */
export function actorsFor(actors: ActivityActor[], scope: ActivityScope): ActivityActor[] {
  return actors.filter((a) => (scope === 'users') === (a.role === 'Analyst'))
}
