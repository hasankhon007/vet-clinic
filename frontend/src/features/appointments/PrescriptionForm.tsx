import { useState, type SubmitEvent } from 'react'
import { ApiError } from '../../shared/api/ApiError'
import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { LoadingState } from '../../shared/ui/LoadingState'
import { SelectField } from '../../shared/ui/SelectField'
import { useMedications } from '../catalog/api'
import { addPrescription, type NewPrescription } from './api'
import { PrescriptionInputs } from './PrescriptionInputs'
import { toPrescriptionFields, type PrescriptionText } from './prescriptionText'
import { useRecordListMutation } from './useRecordListMutation'

const empty: PrescriptionText = { dosage: '', frequency: '', durationDays: '' }

/** Prescribes an active medication of the price list (BR-17). */
export function PrescriptionForm({ appointmentId }: { appointmentId: string }) {
  const medications = useMedications()
  const [medicationId, setMedicationId] = useState('')
  const [text, setText] = useState(empty)
  const add = useRecordListMutation(appointmentId, (prescription: NewPrescription) =>
    addPrescription(appointmentId, prescription),
  )

  if (!medications.data) {
    return medications.error ? (
      <div className="mt-4 flex flex-col items-start gap-2">
        <ErrorMessage message={medications.error.message} />
        <Button onClick={() => void medications.refetch()}>Try again</Button>
      </div>
    ) : (
      <LoadingState />
    )
  }

  const active = medications.data.filter((medication) => medication.isActive)
  if (active.length === 0) {
    return <p className="mt-4 text-slate-600">The price list has no active medications.</p>
  }

  const fieldErrors = add.error instanceof ApiError ? add.error.fieldErrors : {}

  function submit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault()
    add.mutate(
      { medicationId: medicationId || null, ...toPrescriptionFields(text) },
      {
        onSuccess: () => {
          setMedicationId('')
          setText(empty)
        },
      },
    )
  }

  return (
    <form noValidate onSubmit={submit} className="mt-4 flex max-w-xl flex-col items-start gap-4">
      {add.error && Object.keys(fieldErrors).length === 0 && <ErrorMessage message={add.error.message} />}
      <SelectField
        label="Medication"
        value={medicationId}
        onChange={(event) => setMedicationId(event.target.value)}
        errors={fieldErrors.medicationId}
      >
        <option value="">Choose a medication</option>
        {active.map((medication) => (
          <option key={medication.id} value={medication.id}>
            {medication.name}, {medication.dosageForm}
          </option>
        ))}
      </SelectField>
      <PrescriptionInputs value={text} onChange={setText} errors={fieldErrors} />
      <Button type="submit" disabled={add.isPending}>
        {add.isPending ? 'Adding…' : 'Add prescription'}
      </Button>
    </form>
  )
}
