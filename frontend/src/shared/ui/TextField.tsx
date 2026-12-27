import type { InputHTMLAttributes } from 'react'
import { FormField } from './FormField'
import { controlClass } from './styles'

interface TextFieldProps extends Omit<InputHTMLAttributes<HTMLInputElement>, 'id' | 'className'> {
  label: string
  /** Validation messages for this field. */
  errors?: string[]
  hideLabel?: boolean
}

export function TextField({ label, errors, hideLabel, ...input }: TextFieldProps) {
  return (
    <FormField label={label} errors={errors} hideLabel={hideLabel}>
      {(control) => <input {...input} {...control} className={controlClass} />}
    </FormField>
  )
}
