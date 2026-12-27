import { Plus } from 'lucide-react'
import { useState } from 'react'
import { Link, useSearchParams } from 'react-router'
import { ApiError } from '../../shared/api/ApiError'
import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { ErrorState } from '../../shared/ui/ErrorState'
import { LoadingState } from '../../shared/ui/LoadingState'
import { PageHeader } from '../../shared/ui/PageHeader'
import { SelectField } from '../../shared/ui/SelectField'
import { buttonClass } from '../../shared/ui/styles'
import { TextField } from '../../shared/ui/TextField'
import { useCurrentUser } from '../auth/api'
import { appointmentStatuses, useAppointments, useVeterinarians } from './api'
import { AppointmentResults } from './AppointmentResults'
import { PetPicker } from './PetPicker'
import { statusNames } from './statusNames'

export function AppointmentListPage() {
  const { data: user } = useCurrentUser()
  // The filters and the page are kept in the address, so that going back from an appointment shows the same result.
  const [params, setParams] = useSearchParams()
  const appointments = useAppointments(params.toString())
  const veterinarians = useVeterinarians()
  // A new number also empties the pet search, which is not in the address.
  const [clearCount, setClearCount] = useState(0)
  const isFiltered = [...params.keys()].some((key) => key !== 'page')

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

  function clearFilters() {
    setParams({}, { replace: true })
    setClearCount((count) => count + 1)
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
      <PageHeader
        title="Appointments"
        actions={
          user?.role === 'Administrator' && (
            <Link to="/appointments/new" className={buttonClass('primary')}>
              <Plus aria-hidden="true" className="size-4" />
              Book appointment
            </Link>
          )
        }
      />

      <div role="group" aria-label="Filters" className="mt-4 rounded-panel border border-line bg-surface p-4">
        <div className="grid grid-cols-2 items-start gap-3 lg:grid-cols-4">
          <div className="col-span-2 sm:col-span-1">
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
          </div>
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
          <div className="col-span-2 sm:col-span-1">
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
          <div className="col-span-2">
            <PetPicker
              key={clearCount}
              compact
              petId={params.get('petId')}
              onChange={(petId) => setFilter('petId', petId ?? '')}
              errors={fieldErrors.petId}
            />
          </div>
          <div className="col-span-2 flex justify-end lg:pt-6">
            <Button variant="secondary" disabled={!isFiltered} onClick={clearFilters}>
              Clear filters
            </Button>
          </div>
        </div>
        {veterinarians.error && (
          <div className="mt-3">
            <ErrorMessage message={veterinarians.error.message} />
          </div>
        )}
      </div>

      {appointments.isPending && <LoadingState />}
      {appointments.error && (
        <div className="mt-4">
          <ErrorState message={appointments.error.message} onRetry={() => void appointments.refetch()} />
        </div>
      )}
      {appointments.data && (
        <AppointmentResults
          list={appointments.data}
          emptyMessage={
            isFiltered
              ? 'No appointments match the filters.'
              : 'There are no appointments yet.'
          }
          basePath="/appointments"
          onPage={showPage}
        />
      )}
    </>
  )
}
