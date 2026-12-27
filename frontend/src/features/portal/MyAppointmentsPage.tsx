import { useSearchParams } from 'react-router'
import { ErrorState } from '../../shared/ui/ErrorState'
import { LoadingState } from '../../shared/ui/LoadingState'
import { PageHeader } from '../../shared/ui/PageHeader'
import { useAppointments } from '../appointments/api'
import { AppointmentResults } from '../appointments/AppointmentResults'

export function MyAppointmentsPage() {
  // The page is kept in the address, so that going back from an appointment shows the same result.
  const [params, setParams] = useSearchParams()
  const appointments = useAppointments(params.toString())

  return (
    <>
      <PageHeader title="My appointments" description="Your visits to the clinic. Choose a date to see the details." />
      {appointments.isPending && <LoadingState />}
      {appointments.error && <ErrorState error={appointments.error} onRetry={() => void appointments.refetch()} />}
      {appointments.data && (
        <AppointmentResults
          list={appointments.data}
          emptyMessage="You have no appointments."
          basePath="/my/appointments"
          onPage={(page) => setParams(page > 1 ? { page: String(page) } : {})}
        />
      )}
    </>
  )
}
