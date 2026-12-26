import { useQuery } from '@tanstack/react-query'
import { apiRequest, apiSend } from '../../shared/api/client'

export interface Owner {
  id: string
  fullName: string
  phone: string
  email: string | null
  /** The address the owner signs in with, or null without a login. */
  loginEmail: string | null
  /** A deleted owner is only found by ID and cannot be changed. */
  isDeleted: boolean
}

export interface OwnerFields {
  fullName: string
  phone: string
  email: string | null
}

export interface OwnerLogin {
  email: string
  password: string
}

export const ownersKey = ['owners']

export function useOwnerSearch(search: string) {
  return useQuery({
    queryKey: [...ownersKey, 'search', search],
    queryFn: ({ signal }) =>
      apiRequest<Owner[]>(search ? `/api/owners?search=${encodeURIComponent(search)}` : '/api/owners', { signal }),
    // "No match" leads to creating an owner, so it must not come from an earlier visit.
    gcTime: 0,
  })
}

export function useOwner(id: string) {
  return useQuery({
    queryKey: [...ownersKey, 'detail', id],
    queryFn: ({ signal }) => apiRequest<Owner>(`/api/owners/${encodeURIComponent(id)}`, { signal }),
    // The edit form takes its first values from this, so they must not come from an earlier visit.
    gcTime: 0,
  })
}

export function createOwner(owner: OwnerFields): Promise<Owner> {
  return apiRequest('/api/owners', { method: 'POST', body: owner })
}

export function updateOwner(id: string, owner: OwnerFields): Promise<Owner> {
  return apiRequest(`/api/owners/${encodeURIComponent(id)}`, { method: 'PUT', body: owner })
}

/** Also deletes the pets of the owner. */
export function deleteOwner(id: string): Promise<Response> {
  return apiSend(`/api/owners/${encodeURIComponent(id)}`, { method: 'DELETE' })
}

export function createOwnerLogin(id: string, login: OwnerLogin): Promise<Owner> {
  return apiRequest(`/api/owners/${encodeURIComponent(id)}/login`, { method: 'POST', body: login })
}
