import { useQuery } from '@tanstack/react-query'
import { apiRequest, apiSend } from '../../shared/api/client'
import type { AppointmentStatus } from '../appointments/api'

export const speciesOptions = ['Dog', 'Cat', 'Other'] as const
export const sexOptions = ['Male', 'Female', 'Unknown'] as const

export type Species = (typeof speciesOptions)[number]
export type Sex = (typeof sexOptions)[number]

export interface Pet {
  id: string
  ownerId: string
  ownerName: string
  name: string
  species: Species
  breed: string
  sex: Sex
  /** A calendar date as yyyy-MM-dd. */
  dateOfBirth: string
  coloring: string
  chipNumber: string | null
  /** A deleted pet is only found by ID and cannot be changed. */
  isDeleted: boolean
}

/** What a form sends. The server validates it, so a choice not yet made is sent as an empty text. */
export interface PetFields {
  name: string
  species: string
  breed: string
  sex: string
  dateOfBirth: string
  coloring: string
  chipNumber: string | null
}

export const petsKey = ['pets']

export function usePetSearch(search: string) {
  return useQuery({
    queryKey: [...petsKey, 'search', search],
    queryFn: ({ signal }) =>
      apiRequest<Pet[]>(search ? `/api/pets?search=${encodeURIComponent(search)}` : '/api/pets', { signal }),
    gcTime: 0,
  })
}

export function useOwnerPets(ownerId: string) {
  return useQuery({
    queryKey: [...petsKey, 'owner', ownerId],
    queryFn: ({ signal }) => apiRequest<Pet[]>(`/api/pets?ownerId=${encodeURIComponent(ownerId)}`, { signal }),
    gcTime: 0,
  })
}

export function usePet(id: string) {
  return useQuery({
    queryKey: [...petsKey, 'detail', id],
    queryFn: ({ signal }) => apiRequest<Pet>(`/api/pets/${encodeURIComponent(id)}`, { signal }),
    // The edit form takes its first values from this, so they must not come from an earlier visit.
    gcTime: 0,
  })
}

/** What the pet card shows about the visits of a pet. The server decides what counts and in which order. */
export interface PetHistory {
  appointments: {
    id: string
    startTime: string
    veterinarianName: string
    status: AppointmentStatus
    diagnosis: string | null
  }[]
  weights: { appointmentId: string; startTime: string; weight: number }[]
  vaccinations: { lineItemId: string; appointmentId: string; startTime: string; name: string; quantity: number }[]
}

export function usePetHistory(id: string) {
  return useQuery({
    queryKey: [...petsKey, 'history', id],
    queryFn: ({ signal }) => apiRequest<PetHistory>(`/api/pets/${encodeURIComponent(id)}/history`, { signal }),
    // Appointments change on other pages, so each visit of the card asks again.
    gcTime: 0,
  })
}

export function createPet(ownerId: string, pet: PetFields): Promise<Pet> {
  return apiRequest('/api/pets', { method: 'POST', body: { ownerId, ...pet } })
}

export function updatePet(id: string, pet: PetFields): Promise<Pet> {
  return apiRequest(`/api/pets/${encodeURIComponent(id)}`, { method: 'PUT', body: pet })
}

export function deletePet(id: string): Promise<Response> {
  return apiSend(`/api/pets/${encodeURIComponent(id)}`, { method: 'DELETE' })
}
