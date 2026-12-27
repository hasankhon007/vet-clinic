import type { ReactNode } from 'react'
import { useParams } from 'react-router'
import { ApiError } from '../../shared/api/ApiError'
import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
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
    <div className="mt-4 flex flex-col items-start gap-2">
      <ErrorMessage message={appointment.error.message} />
      <Button onClick={() => void appointment.refetch()}>Try again</Button>
    </div>
  ) : (
    <LoadingState />
  )
}
