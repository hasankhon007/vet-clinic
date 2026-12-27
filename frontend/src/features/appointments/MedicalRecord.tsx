import { useMutation, useQueryClient } from '@tanstack/react-query'
import { Panel } from '../../shared/ui/Panel'
import {
  appointmentKey,
  appointmentsKey,
  saveMedicalRecord,
  type Appointment,
  type MedicalRecordFields,
} from './api'
import { MedicalRecordForm } from './MedicalRecordForm'

interface MedicalRecordProps {
  appointment: Appointment
  /** Tells whether the form has unsaved changes, each time that this changes. */
  onUnsavedChange?: (hasChanges: boolean) => void
}

// The same function on every render, as the form requires.
const ignore = () => {}

/** The medical fields: a form when the server says that the signed-in user may change them (BR-6), otherwise text. */
export function MedicalRecord({ appointment, onUnsavedChange = ignore }: MedicalRecordProps) {
  const queryClient = useQueryClient()

  const save = useMutation({
    mutationFn: (fields: MedicalRecordFields) => saveMedicalRecord(appointment.id, fields),
    onSuccess: (updated) => {
      // Only when the page is still open, so that no outdated copy is kept for later.
      queryClient.setQueryData<Appointment>(appointmentKey(appointment.id), (shown) => shown && updated)
    },
    // Also after a failure: a 409 can mean that somebody else changed the status.
    onSettled: () => {
      void queryClient.invalidateQueries({ queryKey: appointmentsKey })
    },
  })

  return (
    <Panel id="medical-record" title="Medical record">
      {/* The form also stays after a refusal, so that the entered text and the reason are not lost. */}
      {appointment.canEditMedicalRecord || save.error ? (
        <MedicalRecordForm
          appointment={appointment}
          error={save.error}
          isPending={save.isPending}
          isSaved={save.isSuccess}
          onSave={(fields) => save.mutate(fields)}
          onUnsavedChange={onUnsavedChange}
        />
      ) : (
        <dl className="mt-3 grid grid-cols-1 gap-x-4 sm:grid-cols-[10rem_minmax(0,1fr)] sm:gap-y-2">
          <Recorded label="Weight" value={appointment.weight === null ? null : `${appointment.weight} kg`} />
          <Recorded label="Anamnesis" value={appointment.anamnesis} />
          <Recorded label="Examination notes" value={appointment.examinationNotes} />
          <Recorded label="Diagnosis" value={appointment.diagnosis} />
        </dl>
      )}
    </Panel>
  )
}

function Recorded({ label, value }: { label: string; value: string | null }) {
  return (
    <>
      <dt className="text-muted">{label}</dt>
      <dd className="mb-2 break-words whitespace-pre-wrap sm:mb-0">{value ?? 'Not recorded'}</dd>
    </>
  )
}
