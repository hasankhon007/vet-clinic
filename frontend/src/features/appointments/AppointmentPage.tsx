import { useState } from 'react'
import { Link } from 'react-router'
import { formatDateTime } from '../../shared/clinicTime'
import { useClinicTimeZone, useCurrentUser } from '../auth/api'
import { AuditLog } from './AuditLog'
import { LineItems } from './LineItems'
import { LoadedAppointment } from './LoadedAppointment'
import { MedicalRecord } from './MedicalRecord'
import { Payments } from './Payments'
import { Prescriptions } from './Prescriptions'
import { StatusActions } from './StatusActions'
import { statusNames } from './statusNames'

export function AppointmentPage() {
  const { data: user } = useCurrentUser()
  const timeZone = useClinicTimeZone()
  const isAdministrator = user?.role === 'Administrator'
  const [hasUnsavedRecord, setHasUnsavedRecord] = useState(false)
  // A new number starts the medical record afresh, without the entered text.
  const [recordVersion, setRecordVersion] = useState(0)

  return (
    <LoadedAppointment>
      {(appointment) => (
        <>
          <div className="flex flex-wrap items-center justify-between gap-4">
            <h1 className="text-2xl font-semibold">Appointment of {appointment.petName}</h1>
            {isAdministrator && appointment.canBeRescheduled && (
              <Link to={`/appointments/${appointment.id}/edit`} className="text-teal-700 underline">
                Reschedule
              </Link>
            )}
          </div>
          <dl className="mt-4 grid max-w-xl grid-cols-[auto_1fr] gap-x-4 gap-y-1">
            <dt className="text-slate-600">Status</dt>
            <dd>{statusNames[appointment.status]}</dd>
            <dt className="text-slate-600">Pet</dt>
            <dd>
              <Link to={`/pets/${appointment.petId}`} className="text-teal-700 underline">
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
          <MedicalRecord
            key={`medical-record-${appointment.id}-${recordVersion}`}
            appointment={appointment}
            onUnsavedChange={setHasUnsavedRecord}
          />
          <LineItems key={`line-items-${appointment.id}`} appointment={appointment} />
          <Prescriptions key={`prescriptions-${appointment.id}`} appointment={appointment} />
          <Payments key={`payments-${appointment.id}`} appointment={appointment} />
          <StatusActions
            key={appointment.id}
            appointment={appointment}
            hasUnsavedRecord={hasUnsavedRecord}
            onRecordClosed={() => setRecordVersion((version) => version + 1)}
          />
          {isAdministrator && <AuditLog appointmentId={appointment.id} />}
        </>
      )}
    </LoadedAppointment>
  )
}
