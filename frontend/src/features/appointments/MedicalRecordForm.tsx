import { useEffect, useState, type SubmitEvent } from 'react'
import { ApiError } from '../../shared/api/ApiError'
import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { TextAreaField } from '../../shared/ui/TextAreaField'
import { TextField } from '../../shared/ui/TextField'
import { readNumber } from '../catalog/numbers'
import type { Appointment, MedicalRecordFields } from './api'

interface MedicalRecordFormProps {
  /** The stored values. */
  appointment: Appointment
  /** Why the last attempt to save failed. */
  error: Error | null
  isPending: boolean
  isSaved: boolean
  onSave: (fields: MedicalRecordFields) => void
  /** Must stay the same function between renders. */
  onUnsavedChange: (hasChanges: boolean) => void
}

export function MedicalRecordForm({
  appointment,
  error,
  isPending,
  isSaved,
  onSave,
  onUnsavedChange,
}: MedicalRecordFormProps) {
  const [weight, setWeight] = useState(appointment.weight === null ? '' : String(appointment.weight))
  const [anamnesis, setAnamnesis] = useState(appointment.anamnesis ?? '')
  const [examinationNotes, setExaminationNotes] = useState(appointment.examinationNotes ?? '')
  const [diagnosis, setDiagnosis] = useState(appointment.diagnosis ?? '')

  const fields: MedicalRecordFields = {
    weight: readWeight(weight),
    anamnesis: anamnesis.trim() || null,
    examinationNotes: examinationNotes.trim() || null,
    diagnosis: diagnosis.trim() || null,
  }
  const hasChanges =
    fields.weight !== appointment.weight ||
    fields.anamnesis !== appointment.anamnesis ||
    fields.examinationNotes !== appointment.examinationNotes ||
    fields.diagnosis !== appointment.diagnosis

  useEffect(() => {
    onUnsavedChange(hasChanges)
    // Without the form there is nothing left to save.
    return () => onUnsavedChange(false)
  }, [hasChanges, onUnsavedChange])

  const fieldErrors = error instanceof ApiError ? error.fieldErrors : {}
  const hasFieldErrors = Object.keys(fieldErrors).length > 0

  function submit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault()
    onSave(fields)
  }

  return (
    // noValidate: the server validates, and its messages are shown next to the fields.
    <form noValidate onSubmit={submit} className="mt-3 flex flex-col gap-4">
      {error && !hasFieldErrors && <ErrorMessage message={error.message} />}

      <div className="max-w-48">
        <TextField
          label="Weight in kg"
          inputMode="decimal"
          value={weight}
          onChange={(event) => setWeight(event.target.value)}
          errors={fieldErrors.weight}
        />
      </div>
      <TextAreaField
        label="Anamnesis"
        value={anamnesis}
        onChange={(event) => setAnamnesis(event.target.value)}
        errors={fieldErrors.anamnesis}
      />
      <TextAreaField
        label="Examination notes"
        value={examinationNotes}
        onChange={(event) => setExaminationNotes(event.target.value)}
        errors={fieldErrors.examinationNotes}
      />
      <TextAreaField
        label="Diagnosis"
        value={diagnosis}
        onChange={(event) => setDiagnosis(event.target.value)}
        errors={fieldErrors.diagnosis}
      />

      <div className="flex flex-wrap items-center gap-4">
        <Button type="submit" disabled={isPending}>
          {isPending ? 'Saving…' : 'Save medical record'}
        </Button>
        {/* Changing the status does not save the form. StatusActions asks first. */}
        <p role="status" className="text-small text-muted">
          {hasChanges ? 'There are unsaved changes.' : isSaved ? 'Saved.' : ''}
        </p>
      </div>
    </form>
  )
}

// Empty means that no weight is recorded. Text that is not a number is sent as 0, which the server refuses with a
// message for the field. Sent as empty, it would remove the stored weight without a word.
function readWeight(text: string): number | null {
  return text.trim() === '' ? null : (readNumber(text) ?? 0)
}
