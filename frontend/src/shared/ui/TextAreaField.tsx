import type { TextareaHTMLAttributes } from 'react'
import { FormField } from './FormField'
import { controlClass } from './styles'

interface TextAreaFieldProps extends Omit<TextareaHTMLAttributes<HTMLTextAreaElement>, 'id' | 'className'> {
  label: string
  /** Validation messages for this field. */
  errors?: string[]
}

export function TextAreaField({ label, errors, ...textarea }: TextAreaFieldProps) {
  return (
    <FormField label={label} errors={errors}>
      {(control) => <textarea rows={3} {...textarea} {...control} className={controlClass} />}
    </FormField>
  )
}
