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

export interface AvailableTransition {
  to: AppointmentStatus
  requiresReason: boolean
}

export interface LineItem {
  id: string
  /** Exactly one of serviceId and medicationId is set. */
  serviceId: string | null
  medicationId: string | null
  /** Service code or medication SKU. */
  code: string
  name: string
  quantity: number
  unitPrice: number
  /** Quantity times unit price, rounded by the server. */
  amount: number
  performerId: string
  performerName: string
}

export interface Prescription {
  id: string
  medicationId: string
  medicationName: string
  dosageForm: string
  dosage: string
  frequency: string
  durationDays: number
}

export interface Payment {
  id: string
  amount: number
  /** ISO 8601 in UTC. */
  date: string
  recordedById: string
  recordedByName: string
}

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
  /** Of the pet, in kilograms. */
  weight: number | null
  anamnesis: string | null
  examinationNotes: string | null
  diagnosis: string | null
  status: AppointmentStatus
  canBeRescheduled: boolean
  /** Whether the signed-in user may change the medical fields, line items and prescriptions now. */
  canEditMedicalRecord: boolean
  /** What the signed-in user may ask for next. The server can still refuse it, for example without a diagnosis. */
  availableTransitions: AvailableTransition[]
  lineItems: LineItem[]
  /** Of all line items. */
  total: number
  prescriptions: Prescription[]
  payments: Payment[]
  /** The total less the payments, as the server calculated it. */
  balance: number
  /** Whether the signed-in user may record a payment now. */
  canRecordPayment: boolean
}

export interface AuditEntry {
  id: number
  userId: string
  userName: string
  /** ISO 8601 in UTC. */
  time: string
  action: 'Booked' | 'StatusChanged' | 'LineItemAdded' | 'LineItemQuantityChanged' | 'LineItemRemoved' | 'PaymentRecorded'
  oldValue: string | null
  newValue: string | null
  reason: string | null
}

/** The list leaves out the long medical texts, the line items, the prescriptions and the payments. */
export type AppointmentListItem = Omit<
  Appointment,
  | 'anamnesis'
  | 'examinationNotes'
  | 'diagnosis'
  | 'lineItems'
  | 'total'
  | 'prescriptions'
  | 'payments'
  | 'balance'
  | 'canRecordPayment'
>

export interface AppointmentList {
  items: AppointmentListItem[]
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

/** Replaces all four medical fields. Null means that nothing is recorded. The server validates them. */
export interface MedicalRecordFields {
  weight: number | null
  anamnesis: string | null
  examinationNotes: string | null
  diagnosis: string | null
}

/** Exactly one of the two IDs is set. The server validates it. */
export interface NewLineItem {
  serviceId: string | null
  medicationId: string | null
  quantity: number | null
}

/** How to take a medication. The server validates it. */
export interface PrescriptionFields {
  dosage: string
  frequency: string
  durationDays: number | null
}

export interface NewPrescription extends PrescriptionFields {
  medicationId: string | null
}

export const appointmentsKey = ['appointments']

export function appointmentKey(id: string) {
  return [...appointmentsKey, 'detail', id]
}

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
    queryKey: appointmentKey(id),
    queryFn: ({ signal }) => apiRequest<Appointment>(`/api/appointments/${encodeURIComponent(id)}`, { signal }),
    // The reschedule form takes its first values from this, so they must not come from an earlier visit.
    gcTime: 0,
  })
}

/** The changes of an appointment, the oldest first. For administrators only. */
export function useAuditLog(appointmentId: string) {
  return useQuery({
    queryKey: [...appointmentsKey, 'audit', appointmentId],
    queryFn: ({ signal }) =>
      apiRequest<AuditEntry[]>(`/api/appointments/${encodeURIComponent(appointmentId)}/audit`, { signal }),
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

export function changeStatus(id: string, to: AppointmentStatus, reason: string | null): Promise<Appointment> {
  return apiRequest(`/api/appointments/${encodeURIComponent(id)}/transitions`, { method: 'POST', body: { to, reason } })
}

export function saveMedicalRecord(id: string, fields: MedicalRecordFields): Promise<Appointment> {
  return apiRequest(`/api/appointments/${encodeURIComponent(id)}/medical-record`, { method: 'PUT', body: fields })
}

function lineItemsPath(appointmentId: string) {
  return `/api/appointments/${encodeURIComponent(appointmentId)}/line-items`
}

export function addLineItem(appointmentId: string, item: NewLineItem): Promise<Appointment> {
  return apiRequest(lineItemsPath(appointmentId), { method: 'POST', body: item })
}

export function changeLineItem(appointmentId: string, lineItemId: string, quantity: number | null): Promise<Appointment> {
  return apiRequest(`${lineItemsPath(appointmentId)}/${encodeURIComponent(lineItemId)}`, {
    method: 'PUT',
    body: { quantity },
  })
}

export function removeLineItem(appointmentId: string, lineItemId: string): Promise<Appointment> {
  return apiRequest(`${lineItemsPath(appointmentId)}/${encodeURIComponent(lineItemId)}`, { method: 'DELETE' })
}

function prescriptionsPath(appointmentId: string) {
  return `/api/appointments/${encodeURIComponent(appointmentId)}/prescriptions`
}

export function addPrescription(appointmentId: string, prescription: NewPrescription): Promise<Appointment> {
  return apiRequest(prescriptionsPath(appointmentId), { method: 'POST', body: prescription })
}

export function changePrescription(
  appointmentId: string,
  prescriptionId: string,
  fields: PrescriptionFields,
): Promise<Appointment> {
  return apiRequest(`${prescriptionsPath(appointmentId)}/${encodeURIComponent(prescriptionId)}`, {
    method: 'PUT',
    body: fields,
  })
}

export function removePrescription(appointmentId: string, prescriptionId: string): Promise<Appointment> {
  return apiRequest(`${prescriptionsPath(appointmentId)}/${encodeURIComponent(prescriptionId)}`, { method: 'DELETE' })
}

export function recordPayment(appointmentId: string, amount: number | null): Promise<Appointment> {
  return apiRequest(`/api/appointments/${encodeURIComponent(appointmentId)}/payments`, {
    method: 'POST',
    body: { amount },
  })
}
