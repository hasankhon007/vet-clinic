import { useState } from 'react'
import { Link } from 'react-router'
import { useCurrentUser } from '../auth/api'
import { AppointmentFacts } from './AppointmentFacts'
import { AuditLog } from './AuditLog'
import { LineItems } from './LineItems'
import { LoadedAppointment } from './LoadedAppointment'
import { MedicalRecord } from './MedicalRecord'
import { Payments } from './Payments'
import { Prescriptions } from './Prescriptions'
import { StatusActions } from './StatusActions'

export function AppointmentPage() {
  const { data: user } = useCurrentUser()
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
          <AppointmentFacts appointment={appointment} petPath={`/pets/${appointment.petId}`} />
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
