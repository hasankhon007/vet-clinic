import { Link } from 'react-router'
import { PageHeader } from '../../shared/ui/PageHeader'
import { linkClass } from '../../shared/ui/styles'
import { AppointmentForm } from './AppointmentForm'
import { LoadedAppointment } from './LoadedAppointment'

export function EditAppointmentPage() {
  return (
    <>
      <PageHeader title="Reschedule appointment" />
      <LoadedAppointment>
        {(appointment) =>
          appointment.canBeRescheduled ? (
            <>
              <p className="mt-2 text-muted">Pet: {appointment.petName}</p>
              <AppointmentForm key={appointment.id} appointment={appointment} />
            </>
          ) : (
            <>
              <p className="mt-2 text-muted">Only a scheduled appointment can be changed.</p>
              <Link to={`/appointments/${appointment.id}`} className={linkClass}>
                Back to the appointment
              </Link>
            </>
          )
        }
      </LoadedAppointment>
    </>
  )
}
