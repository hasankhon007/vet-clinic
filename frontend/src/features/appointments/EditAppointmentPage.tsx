import { Link } from 'react-router'
import { AppointmentForm } from './AppointmentForm'
import { LoadedAppointment } from './LoadedAppointment'

export function EditAppointmentPage() {
  return (
    <>
      <h1 className="text-2xl font-semibold">Reschedule appointment</h1>
      <LoadedAppointment>
        {(appointment) =>
          appointment.canBeRescheduled ? (
            <>
              <p className="mt-2 text-slate-600">Pet: {appointment.petName}</p>
              <AppointmentForm key={appointment.id} appointment={appointment} />
            </>
          ) : (
            <>
              <p className="mt-2 text-slate-600">Only a scheduled appointment can be changed.</p>
              <Link to={`/appointments/${appointment.id}`} className="text-teal-700 underline">
                Back to the appointment
              </Link>
            </>
          )
        }
      </LoadedAppointment>
    </>
  )
}
