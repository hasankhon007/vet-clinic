import { useQuery } from '@tanstack/react-query'
import { apiRequest } from '../../shared/api/client'

export const categoryOptions = ['Examination', 'Vaccination', 'Diagnostics', 'Surgery', 'Other'] as const

export type ServiceCategory = (typeof categoryOptions)[number]

export interface Service {
  id: string
  code: string
  name: string
  category: ServiceCategory
  durationMinutes: number
  price: number
  isActive: boolean
}

export interface Medication {
  id: string
  sku: string
  name: string
  dosageForm: string
  purchasePrice: number
  salePrice: number
  isActive: boolean
}

/** What a form sends. The server validates it, so a number that cannot be read is sent as null. */
export interface ServiceFields {
  code: string
  name: string
  category: string
  durationMinutes: number | null
  price: number | null
}

export interface MedicationFields {
  sku: string
  name: string
  dosageForm: string
  purchasePrice: number | null
  salePrice: number | null
}

export const servicesKey = ['services']
export const medicationsKey = ['medications']

export function useServices() {
  return useQuery({
    queryKey: servicesKey,
    queryFn: ({ signal }) => apiRequest<Service[]>('/api/services', { signal }),
  })
}

export function useService(id: string) {
  return useQuery({
    queryKey: [...servicesKey, id],
    queryFn: ({ signal }) => apiRequest<Service>(`/api/services/${encodeURIComponent(id)}`, { signal }),
    // The edit form takes its first values from this, so they must not come from an earlier visit.
    gcTime: 0,
  })
}

export function createService(service: ServiceFields): Promise<Service> {
  return apiRequest('/api/services', { method: 'POST', body: service })
}

export function updateService(id: string, service: ServiceFields): Promise<Service> {
  return apiRequest(`/api/services/${encodeURIComponent(id)}`, { method: 'PUT', body: service })
}

export function setServiceActive(id: string, active: boolean): Promise<Service> {
  return apiRequest(`/api/services/${encodeURIComponent(id)}/${active ? 'activate' : 'deactivate'}`, { method: 'POST' })
}

export function useMedications() {
  return useQuery({
    queryKey: medicationsKey,
    queryFn: ({ signal }) => apiRequest<Medication[]>('/api/medications', { signal }),
  })
}

export function useMedication(id: string) {
  return useQuery({
    queryKey: [...medicationsKey, id],
    queryFn: ({ signal }) => apiRequest<Medication>(`/api/medications/${encodeURIComponent(id)}`, { signal }),
    // The edit form takes its first values from this, so they must not come from an earlier visit.
    gcTime: 0,
  })
}

export function createMedication(medication: MedicationFields): Promise<Medication> {
  return apiRequest('/api/medications', { method: 'POST', body: medication })
}

export function updateMedication(id: string, medication: MedicationFields): Promise<Medication> {
  return apiRequest(`/api/medications/${encodeURIComponent(id)}`, { method: 'PUT', body: medication })
}

export function setMedicationActive(id: string, active: boolean): Promise<Medication> {
  return apiRequest(`/api/medications/${encodeURIComponent(id)}/${active ? 'activate' : 'deactivate'}`, {
    method: 'POST',
  })
}
