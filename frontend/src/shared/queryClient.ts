import { QueryClient } from '@tanstack/react-query'
import { ApiError } from './api/ApiError'

export function createQueryClient(): QueryClient {
  return new QueryClient({
    defaultOptions: {
      queries: {
        // A refusal such as 401, 403 or 404 does not change when asked again.
        retry: (failures, error) => failures < 2 && !(error instanceof ApiError && error.status >= 400 && error.status < 500),
      },
    },
  })
}
