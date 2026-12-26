import { useQuery } from '@tanstack/react-query'
import { apiRequest } from '../../shared/api/client'

export type Role = 'Administrator' | 'Veterinarian' | 'PetOwner'

export interface CurrentUser {
  id: string
  email: string
  role: Role
  employeeId: string | null
}

export interface Credentials {
  email: string
  password: string
}

export interface SignInResult {
  accessToken: string
  expiresAt: string
}

export function signIn(credentials: Credentials): Promise<SignInResult> {
  return apiRequest('/api/auth/login', { method: 'POST', body: credentials })
}

/** The signed-in user. Under the protected routes its data is always there. */
export function useCurrentUser(enabled = true) {
  return useQuery({
    queryKey: ['current-user'],
    queryFn: ({ signal }) => apiRequest<CurrentUser>('/api/auth/me', { signal }),
    enabled,
  })
}
