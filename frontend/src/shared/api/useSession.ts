import { useSyncExternalStore } from 'react'
import { getToken, hasSessionExpired, subscribeToSession } from './session'

export function useSession() {
  const token = useSyncExternalStore(subscribeToSession, getToken)
  const expired = useSyncExternalStore(subscribeToSession, hasSessionExpired)
  return { token, expired }
}
