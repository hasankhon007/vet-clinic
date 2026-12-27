import type { SelectHTMLAttributes } from 'react'
import { FormField } from './FormField'
import { controlClass } from './styles'

interface SelectFieldProps extends Omit<SelectHTMLAttributes<HTMLSelectElement>, 'id' | 'className'> {
  label: string
  /** Validation messages for this field. */
  errors?: string[]
}

export function SelectField({ label, errors, ...select }: SelectFieldProps) {
  return (
    <FormField label={label} errors={errors}>
      {(control) => <select {...select} {...control} className={controlClass} />}
    </FormField>
  )
}
