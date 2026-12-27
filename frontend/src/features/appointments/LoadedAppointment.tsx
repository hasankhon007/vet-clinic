import type { ReactNode } from 'react'
import { useParams } from 'react-router'
import { ApiError } from '../../shared/api/ApiError'
import { ErrorState } from '../../shared/ui/ErrorState'
import { LoadingState } from '../../shared/ui/LoadingState'
import { useAppointment, type Appointment } from './api'

interface LoadedAppointmentProps {
  children: (appointment: Appointment) => ReactNode
  /** Shown instead of the message of the server when there is no such appointment. */
  notFound?: ReactNode
}

/** Loads the appointment named in the address and shows the loading and error states until it is there. */
export function LoadedAppointment({ children, notFound }: LoadedAppointmentProps) {
  const { id = '' } = useParams()
  const appointment = useAppointment(id)

  if (notFound && appointment.error instanceof ApiError && appointment.error.status === 404) {
    return notFound
  }

  if (appointment.data) {
    return children(appointment.data)
  }

  return appointment.error ? (
    <ErrorState message={appointment.error.message} onRetry={() => void appointment.refetch()} />
  ) : (
    <LoadingState />
  )
}
