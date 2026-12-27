import { TextField } from '../../shared/ui/TextField'
import type { PrescriptionText } from './prescriptionText'

interface PrescriptionInputsProps {
  value: PrescriptionText
  onChange: (value: PrescriptionText) => void
  errors: Record<string, string[]>
}

export function PrescriptionInputs({ value, onChange, errors }: PrescriptionInputsProps) {
  return (
    <>
      <TextField
        label="Dosage"
        value={value.dosage}
        onChange={(event) => onChange({ ...value, dosage: event.target.value })}
        errors={errors.dosage}
      />
      <TextField
        label="Frequency"
        value={value.frequency}
        onChange={(event) => onChange({ ...value, frequency: event.target.value })}
        errors={errors.frequency}
      />
      <TextField
        label="Course duration in days"
        inputMode="numeric"
        value={value.durationDays}
        onChange={(event) => onChange({ ...value, durationDays: event.target.value })}
        errors={errors.durationDays}
      />
    </>
  )
}
