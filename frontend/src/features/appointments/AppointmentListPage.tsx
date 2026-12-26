import { Link, useSearchParams } from 'react-router'
import { ApiError } from '../../shared/api/ApiError'
import { formatDateTime } from '../../shared/clinicTime'
import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { LoadingState } from '../../shared/ui/LoadingState'
import { SelectField } from '../../shared/ui/SelectField'
import { TextField } from '../../shared/ui/TextField'
import { useClinicTimeZone, useCurrentUser } from '../auth/api'
import { appointmentStatuses, useAppointments, useVeterinarians, type AppointmentList } from './api'
import { PetPicker } from './PetPicker'
import { statusNames } from './statusNames'

export function AppointmentListPage() {
  const { data: user } = useCurrentUser()
  // The filters and the page are kept in the address, so that going back from an appointment shows the same result.
  const [params, setParams] = useSearchParams()
  const appointments = useAppointments(params.toString())
  const veterinarians = useVeterinarians()

  function setFilter(name: string, value: string) {
    const next = new URLSearchParams(params)
    if (value) {
      next.set(name, value)
    } else {
      next.delete(name)
    }
    // A changed filter starts again from the first page.
    next.delete('page')
    setParams(next, { replace: true })
  }

  function showPage(page: number) {
    const next = new URLSearchParams(params)
    if (page > 1) {
      next.set('page', String(page))
    } else {
      next.delete('page')
    }
    setParams(next)
  }

  const fieldErrors = appointments.error instanceof ApiError ? appointments.error.fieldErrors : {}

  return (
    <>
      <div className="flex flex-wrap items-center justify-between gap-4">
        <h1 className="text-2xl font-semibold">Appointments</h1>
        {user?.role === 'Administrator' && (
          <Link to="/appointments/new" className="text-teal-700 underline">
            Book appointment
          </Link>
        )}
      </div>

      <div role="group" aria-label="Filters" className="mt-4 flex flex-col gap-4">
        <div className="flex flex-wrap items-start gap-4">
          <SelectField
            label="Status"
            value={params.get('status') ?? ''}
            onChange={(event) => setFilter('status', event.target.value)}
            errors={fieldErrors.status}
          >
            <option value="">All statuses</option>
            {appointmentStatuses.map((status) => (
              <option key={status} value={status}>
                {statusNames[status]}
              </option>
            ))}
          </SelectField>
          <TextField
            label="From date"
            type="date"
            value={params.get('from') ?? ''}
            onChange={(event) => setFilter('from', event.target.value)}
            errors={fieldErrors.from}
          />
          <TextField
            label="To date"
            type="date"
            value={params.get('to') ?? ''}
            onChange={(event) => setFilter('to', event.target.value)}
            errors={fieldErrors.to}
          />
          <SelectField
            label="Veterinarian"
            value={params.get('veterinarianId') ?? ''}
            onChange={(event) => setFilter('veterinarianId', event.target.value)}
            errors={fieldErrors.veterinarianId}
          >
            <option value="">All veterinarians</option>
            {veterinarians.data?.map((veterinarian) => (
              <option key={veterinarian.id} value={veterinarian.id}>
                {veterinarian.fullName}
                {!veterinarian.isActive && ' (deactivated)'}
              </option>
            ))}
          </SelectField>
        </div>
        {veterinarians.error && <ErrorMessage message={veterinarians.error.message} />}
        <PetPicker
          petId={params.get('petId')}
          onChange={(petId) => setFilter('petId', petId ?? '')}
          errors={fieldErrors.petId}
        />
      </div>

      {appointments.isPending && <LoadingState />}
      {appointments.error && (
        <div className="mt-4 flex flex-col items-start gap-2">
          <ErrorMessage message={appointments.error.message} />
          <Button onClick={() => void appointments.refetch()}>Try again</Button>
        </div>
      )}
      {appointments.data && (
        <Results list={appointments.data} filtered={[...params.keys()].some((key) => key !== 'page')} onPage={showPage} />
      )}
    </>
  )
}

interface ResultsProps {
  list: AppointmentList
  filtered: boolean
  onPage: (page: number) => void
}

function Results({ list, filtered, onPage }: ResultsProps) {
  const timeZone = useClinicTimeZone()
  const pageCount = Math.max(1, Math.ceil(list.totalCount / list.pageSize))

  if (list.totalCount === 0) {
    return (
      <p className="mt-4 text-slate-600">
        {filtered ? 'No appointments match the filters.' : 'There are no appointments yet.'}
      </p>
    )
  }

  return (
    <>
      <div className="mt-4 overflow-x-auto">
        <table className="w-full text-left">
          <caption className="text-left text-sm text-slate-600">Times are in {timeZone} time.</caption>
          <thead>
            <tr className="border-b border-slate-300">
              <th scope="col" className="py-2 pr-4">Start</th>
              <th scope="col" className="py-2 pr-4">Minutes</th>
              <th scope="col" className="py-2 pr-4">Pet</th>
              <th scope="col" className="py-2 pr-4">Veterinarian</th>
              <th scope="col" className="py-2">Status</th>
            </tr>
          </thead>
          <tbody>
            {list.items.map((appointment) => (
              <tr key={appointment.id} className="border-b border-slate-200">
                <td className="py-2 pr-4">
                  <Link to={`/appointments/${appointment.id}`} className="text-teal-700 underline">
                    {formatDateTime(appointment.startTime, timeZone)}
                  </Link>
                </td>
                <td className="py-2 pr-4">{appointment.durationMinutes}</td>
                <td className="py-2 pr-4">{appointment.petName}</td>
                <td className="py-2 pr-4">{appointment.veterinarianName}</td>
                <td className="py-2">{statusNames[appointment.status]}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <nav aria-label="Pages" className="mt-4 flex flex-wrap items-center gap-4">
        <Button disabled={list.page <= 1} onClick={() => onPage(Math.min(list.page - 1, pageCount))}>
          Previous
        </Button>
        <span>
          Page {list.page} of {pageCount}, {list.totalCount} in total
        </span>
        <Button disabled={list.page >= pageCount} onClick={() => onPage(list.page + 1)}>
          Next
        </Button>
      </nav>
    </>
  )
}
