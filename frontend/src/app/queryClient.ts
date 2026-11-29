import { QueryClient } from '@tanstack/react-query'
import { toApiError } from '../lib/api/errors'

/** Server-state defaults (docs/foundation/15 → "Server state"). */
export const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: 30_000,
      refetchOnWindowFocus: false,
      // Retry once for network/server errors; never retry 4xx (validation, permission, not found, rate limit).
      retry: (failureCount, error) => !toApiError(error).isClientError && failureCount < 1,
    },
    mutations: {
      retry: false,
    },
  },
})
