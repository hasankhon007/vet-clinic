import { useSearchParams } from 'react-router'
import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { LoadingState } from '../../shared/ui/LoadingState'
import { useAppointments } from '../appointments/api'
import { AppointmentResults } from '../appointments/AppointmentResults'

export function MyAppointmentsPage() {
  // The page is kept in the address, so that going back from an appointment shows the same result.
  const [params, setParams] = useSearchParams()
  const appointments = useAppointments(params.toString())

  return (
    <>
      <h1 className="text-2xl font-semibold">My appointments</h1>
      {appointments.isPending && <LoadingState />}
      {appointments.error && (
        <div className="mt-4 flex flex-col items-start gap-2">
          <ErrorMessage message={appointments.error.message} />
          <Button onClick={() => void appointments.refetch()}>Try again</Button>
        </div>
      )}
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
