import { useQuery } from '@tanstack/react-query'
import { apiRequest } from '../../shared/api/client'
import { appointmentsKey, type Appointment, type AppointmentList, type Payment } from '../appointments/api'

export interface OwnPayment extends Payment {
  appointmentId: string
  petName: string
}

// There is no list of payments, so they are read from each appointment of the owner, on all pages of the list.
async function readPayments(signal: AbortSignal): Promise<OwnPayment[]> {
  const ids: string[] = []
  let page = 1
  let list: AppointmentList
  do {
    // 100 is the largest page that the server gives.
    list = await apiRequest<AppointmentList>(`/api/appointments?page=${page}&pageSize=100`, { signal })
    ids.push(...list.items.map((appointment) => appointment.id))
    page += 1
  } while (list.items.length > 0 && ids.length < list.totalCount)

  const appointments = await Promise.all(
    ids.map((id) => apiRequest<Appointment>(`/api/appointments/${encodeURIComponent(id)}`, { signal })),
  )

  return appointments
    .flatMap((appointment) =>
      appointment.payments.map((payment) => ({
        ...payment,
        appointmentId: appointment.id,
        petName: appointment.petName,
      })),
    )
    .sort((first, second) => Date.parse(second.date) - Date.parse(first.date))
}

/** All payments of the signed-in pet owner, the latest first. */
export function useOwnPayments() {
  return useQuery({
    queryKey: [...appointmentsKey, 'own-payments'],
    queryFn: ({ signal }) => readPayments(signal),
  })
}
