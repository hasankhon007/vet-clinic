import { PageHeader } from '../../shared/ui/PageHeader'
import { AppointmentForm } from './AppointmentForm'

export function NewAppointmentPage() {
  return (
    <>
      <PageHeader title="Book appointment" />
      <AppointmentForm />
    </>
  )
}
