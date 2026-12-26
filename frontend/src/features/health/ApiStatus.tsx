import { useQuery } from '@tanstack/react-query'
import { apiSend } from '../../shared/api/client'

export function ApiStatus() {
  const health = useQuery({
    queryKey: ['health'],
    queryFn: async ({ signal }) => {
      await apiSend('/api/health', { signal })
      return true
    },
    retry: false,
  })

  const status = health.isPending ? 'checking' : health.isError ? 'offline' : 'online'

  return <p className="text-sm text-slate-500">API status: {status}</p>
}
