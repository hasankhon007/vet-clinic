import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { apiRequest } from '../../shared/api/client'

export const appointmentStatuses = [
  'Scheduled',
  'CheckedIn',
  'InProgress',
  'OnHold',
  'Ready',
  'Paid',
  'Closed',
  'Cancelled',
] as const

export type AppointmentStatus = (typeof appointmentStatuses)[number]

export interface Appointment {
  id: string
  petId: string
  petName: string
  veterinarianId: string
  veterinarianName: string
  administratorId: string
  administratorName: string
  /** ISO 8601 in UTC. */
  startTime: string
  durationMinutes: number
  endTime: string
  complaint: string
  status: AppointmentStatus
  canBeRescheduled: boolean
}

export interface AppointmentList {
  items: Appointment[]
  page: number
  pageSize: number
  totalCount: number
}

export interface Veterinarian {
  id: string
  fullName: string
  isActive: boolean
}

/** What a form sends to book or reschedule. The server validates it. */
export interface AppointmentFields {
  veterinarianId: string | null
  startTime: string
  durationMinutes: number | null
  complaint: string
}

export const appointmentsKey = ['appointments']

/** @param query The filters and the page as a query string, without the question mark. */
export function useAppointments(query: string) {
  return useQuery({
    queryKey: [...appointmentsKey, 'list', query],
    queryFn: ({ signal }) =>
      apiRequest<AppointmentList>(query ? `/api/appointments?${query}` : '/api/appointments', { signal }),
    // The old page stays while the next one loads.
    placeholderData: keepPreviousData,
  })
}

export function useAppointment(id: string) {
  return useQuery({
    queryKey: [...appointmentsKey, 'detail', id],
    queryFn: ({ signal }) => apiRequest<Appointment>(`/api/appointments/${encodeURIComponent(id)}`, { signal }),
    // The reschedule form takes its first values from this, so they must not come from an earlier visit.
    gcTime: 0,
  })
}

export function useVeterinarians() {
  return useQuery({
    queryKey: ['veterinarians'],
    queryFn: ({ signal }) => apiRequest<Veterinarian[]>('/api/veterinarians', { signal }),
  })
}

export function bookAppointment(petId: string | null, fields: AppointmentFields): Promise<Appointment> {
  return apiRequest('/api/appointments', { method: 'POST', body: { petId, ...fields } })
}

export function rescheduleAppointment(id: string, fields: AppointmentFields): Promise<Appointment> {
  return apiRequest(`/api/appointments/${encodeURIComponent(id)}`, { method: 'PUT', body: fields })
}
