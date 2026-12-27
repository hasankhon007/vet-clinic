import { useState } from 'react'
import { Link } from 'react-router'
import { PageHeader } from '../../shared/ui/PageHeader'
import { buttonClass } from '../../shared/ui/styles'
import { useCurrentUser } from '../auth/api'
import { AppointmentFacts } from './AppointmentFacts'
import { AuditLog } from './AuditLog'
import { LineItems } from './LineItems'
import { LoadedAppointment } from './LoadedAppointment'
import { MedicalRecord } from './MedicalRecord'
import { Payments } from './Payments'
import { Prescriptions } from './Prescriptions'
import { ProgressLine } from './ProgressLine'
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
        <div className="flex flex-col gap-section">
          <PageHeader
            title={`Appointment of ${appointment.petName}`}
            actions={
              isAdministrator &&
              appointment.canBeRescheduled && (
                <Link to={`/appointments/${appointment.id}/edit`} className={buttonClass('secondary')}>
                  Reschedule
                </Link>
              )
            }
          />
          <AppointmentFacts appointment={appointment} petPath={`/pets/${appointment.petId}`} />
          <ProgressLine status={appointment.status} />
          {/* The side column follows the main one in the page, and so on narrow screens and for the keyboard. */}
          <div className="grid items-start gap-section xl:grid-cols-[minmax(0,1fr)_22rem] xl:grid-rows-[auto_1fr]">
            <div className="flex min-w-0 flex-col gap-section">
              <MedicalRecord
                key={`medical-record-${appointment.id}-${recordVersion}`}
                appointment={appointment}
                onUnsavedChange={setHasUnsavedRecord}
              />
              <LineItems key={`line-items-${appointment.id}`} appointment={appointment} />
              <Prescriptions key={`prescriptions-${appointment.id}`} appointment={appointment} />
            </div>
            <div className="flex min-w-0 flex-col gap-section xl:col-start-2 xl:row-span-2 xl:row-start-1">
              <StatusActions
                key={appointment.id}
                appointment={appointment}
                hasUnsavedRecord={hasUnsavedRecord}
                onRecordClosed={() => setRecordVersion((version) => version + 1)}
              />
              <Payments key={`payments-${appointment.id}`} appointment={appointment} />
            </div>
            {isAdministrator && <AuditLog appointmentId={appointment.id} />}
          </div>
        </div>
      )}
    </LoadedAppointment>
  )
}
