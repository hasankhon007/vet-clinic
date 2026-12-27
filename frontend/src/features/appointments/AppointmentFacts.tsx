import { Link } from 'react-router'
import { formatDateTime } from '../../shared/clinicTime'
import { useClinicTimeZone } from '../auth/api'
import type { Appointment } from './api'
import { statusNames } from './statusNames'

/** The booking data of an appointment. The pet links to the page that the reader may open. */
export function AppointmentFacts({ appointment, petPath }: { appointment: Appointment; petPath: string }) {
  const timeZone = useClinicTimeZone()

  return (
    <>
      <dl className="mt-4 grid max-w-xl grid-cols-[auto_1fr] gap-x-4 gap-y-1">
        <dt className="text-slate-600">Status</dt>
        <dd>{statusNames[appointment.status]}</dd>
        <dt className="text-slate-600">Pet</dt>
        <dd>
          <Link to={petPath} className="text-teal-700 underline">
            {appointment.petName}
          </Link>
        </dd>
        <dt className="text-slate-600">Veterinarian</dt>
        <dd>{appointment.veterinarianName}</dd>
        <dt className="text-slate-600">Start</dt>
        <dd>{formatDateTime(appointment.startTime, timeZone)}</dd>
        <dt className="text-slate-600">End</dt>
        <dd>{formatDateTime(appointment.endTime, timeZone)}</dd>
        <dt className="text-slate-600">Duration</dt>
        <dd>{appointment.durationMinutes} minutes</dd>
        <dt className="text-slate-600">Complaint</dt>
        <dd className="whitespace-pre-wrap">{appointment.complaint}</dd>
        <dt className="text-slate-600">Responsible administrator</dt>
        <dd>{appointment.administratorName}</dd>
      </dl>
      <p className="mt-2 text-sm text-slate-600">Times are in {timeZone} time.</p>
    </>
  )
}
