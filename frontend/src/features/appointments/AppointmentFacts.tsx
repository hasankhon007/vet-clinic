import { Link } from 'react-router'
import { formatDateTime } from '../../shared/clinicTime'
import { Fact, Facts } from '../../shared/ui/Facts'
import { linkClass, panelClass } from '../../shared/ui/styles'
import { useClinicTimeZone } from '../auth/api'
import type { Appointment } from './api'
import { StatusBadge } from './StatusBadge'

/** The booking data of an appointment. The pet links to the page that the reader may open. */
export function AppointmentFacts({ appointment, petPath }: { appointment: Appointment; petPath: string }) {
  const timeZone = useClinicTimeZone()

  return (
    <div className={`p-panel ${panelClass}`}>
      <Facts className="grid-cols-2 lg:grid-cols-[1fr_1fr_1.25fr_1.25fr_auto]">
        <Fact label="Pet">
          <Link to={petPath} className={linkClass}>
            {appointment.petName}
          </Link>
        </Fact>
        <Fact label="Veterinarian">{appointment.veterinarianName}</Fact>
        <Fact label="Start">{formatDateTime(appointment.startTime, timeZone)}</Fact>
        <Fact label="End">{formatDateTime(appointment.endTime, timeZone)}</Fact>
        <Fact label="Status">
          <StatusBadge status={appointment.status} />
        </Fact>
        <Fact label="Duration">{appointment.durationMinutes} minutes</Fact>
        <Fact label="Responsible administrator">{appointment.administratorName}</Fact>
        <Fact label="Complaint" className="col-span-2 lg:col-span-3">
          <span className="whitespace-pre-wrap">{appointment.complaint}</span>
        </Fact>
      </Facts>
      <p className="mt-3 text-small text-muted">Times are in {timeZone} time.</p>
    </div>
  )
}
