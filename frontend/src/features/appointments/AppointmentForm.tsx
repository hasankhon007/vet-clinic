import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { ApiError } from '../../shared/api/ApiError'
import { fromDateTimeInput, toDateTimeInput } from '../../shared/clinicTime'
import { ErrorState } from '../../shared/ui/ErrorState'
import { FieldGroup } from '../../shared/ui/FieldGroup'
import { FormCard } from '../../shared/ui/FormCard'
import { LoadingState } from '../../shared/ui/LoadingState'
import { SelectField } from '../../shared/ui/SelectField'
import { TextAreaField } from '../../shared/ui/TextAreaField'
import { TextField } from '../../shared/ui/TextField'
import { useClinicTimeZone } from '../auth/api'
import {
  appointmentsKey,
  bookAppointment,
  rescheduleAppointment,
  useVeterinarians,
  type Appointment,
  type Veterinarian,
} from './api'
import { PetPicker } from './PetPicker'

/** Books an appointment, or reschedules the given one. The pet cannot be changed. */
export function AppointmentForm({ appointment }: { appointment?: Appointment }) {
  const veterinarians = useVeterinarians()

  if (veterinarians.data) {
    const active = veterinarians.data.filter((veterinarian) => veterinarian.isActive)
    return <Fields appointment={appointment} veterinarians={active} />
  }

  return veterinarians.error ? (
    <ErrorState error={veterinarians.error} onRetry={() => void veterinarians.refetch()} />
  ) : (
    <LoadingState />
  )
}

function Fields({ appointment, veterinarians }: { appointment?: Appointment; veterinarians: Veterinarian[] }) {
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const timeZone = useClinicTimeZone()
  const initialStart = appointment ? toDateTimeInput(appointment.startTime, timeZone) : ''
  const [petId, setPetId] = useState<string | null>(null)
  const [veterinarianId, setVeterinarianId] = useState(appointment?.veterinarianId ?? '')
  const [start, setStart] = useState(initialStart)
  const [duration, setDuration] = useState(String(appointment?.durationMinutes ?? 30))
  const [complaint, setComplaint] = useState(appointment?.complaint ?? '')

  // A veterinarian who is not offered must not be sent without being seen.
  const chosenVeterinarian = veterinarians.some((veterinarian) => veterinarian.id === veterinarianId)
    ? veterinarianId
    : ''

  const save = useMutation({
    mutationFn: () => {
      const fields = {
        veterinarianId: chosenVeterinarian || null,
        // An untouched start is sent as it was stored, so that it does not count as moved.
        startTime:
          appointment && start === initialStart ? appointment.startTime : fromDateTimeInput(start, timeZone),
        durationMinutes: readDuration(duration),
        complaint,
      }
      return appointment ? rescheduleAppointment(appointment.id, fields) : bookAppointment(petId, fields)
    },
    onSuccess: async (saved) => {
      await queryClient.invalidateQueries({ queryKey: appointmentsKey })
      await navigate(`/appointments/${saved.id}`)
    },
  })

  const fieldErrors = save.error instanceof ApiError ? save.error.fieldErrors : {}
  return (
    <FormCard
      onSubmit={() => save.mutate()}
      error={save.error}
      isPending={save.isPending}
      submitLabel={appointment ? 'Save' : 'Book'}
      cancelTo={appointment ? `/appointments/${appointment.id}` : '/appointments'}
    >
      {!appointment && <PetPicker petId={petId} onChange={setPetId} errors={fieldErrors.petId} />}
      <FieldGroup title="Visit">
        <div className="sm:col-span-2">
          <SelectField
            label="Veterinarian"
            value={chosenVeterinarian}
            onChange={(event) => setVeterinarianId(event.target.value)}
            errors={fieldErrors.veterinarianId}
          >
            <option value="">Choose…</option>
            {veterinarians.map((veterinarian) => (
              <option key={veterinarian.id} value={veterinarian.id}>
                {veterinarian.fullName}
              </option>
            ))}
          </SelectField>
        </div>
        <TextField
          label={`Start (${timeZone} time)`}
          type="datetime-local"
          value={start}
          onChange={(event) => setStart(event.target.value)}
          errors={fieldErrors.startTime}
        />
        <TextField
          label="Duration in minutes"
          type="number"
          min={1}
          value={duration}
          onChange={(event) => setDuration(event.target.value)}
          errors={fieldErrors.durationMinutes}
        />
        <div className="sm:col-span-2">
          <TextAreaField
            label="Complaint"
            value={complaint}
            onChange={(event) => setComplaint(event.target.value)}
            errors={fieldErrors.complaint}
          />
        </div>
      </FieldGroup>
    </FormCard>
  )
}

// Empty leaves the choice to the server. Anything but a whole number is sent as 0, which the server refuses
// with a message for the field.
function readDuration(text: string): number | null {
  if (text === '') {
    return null
  }

  const minutes = Number(text)
  return Number.isInteger(minutes) && Math.abs(minutes) <= 2_147_483_647 ? minutes : 0
}
