import { AppointmentFacts } from '../appointments/AppointmentFacts'
import { LineItems } from '../appointments/LineItems'
import { LoadedAppointment } from '../appointments/LoadedAppointment'
import { MedicalRecord } from '../appointments/MedicalRecord'
import { Payments } from '../appointments/Payments'
import { Prescriptions } from '../appointments/Prescriptions'
import { NotFoundPage } from '../layout/NotFoundPage'

/**
 * One appointment as its pet owner reads it, without status actions and audit log. The sections offer changes only when
 * the server allows them, which it never does for a pet owner.
 */
export function MyAppointmentPage() {
  return (
    <LoadedAppointment notFound={<NotFoundPage />}>
      {(appointment) => (
        <>
          <h1 className="text-2xl font-semibold">Appointment of {appointment.petName}</h1>
          <AppointmentFacts appointment={appointment} petPath={`/my/pets/${appointment.petId}`} />
          <MedicalRecord key={`medical-record-${appointment.id}`} appointment={appointment} />
          <LineItems key={`line-items-${appointment.id}`} appointment={appointment} showCodes={false} />
          <Prescriptions key={`prescriptions-${appointment.id}`} appointment={appointment} />
          <Payments key={`payments-${appointment.id}`} appointment={appointment} />
        </>
      )}
    </LoadedAppointment>
  )
}
