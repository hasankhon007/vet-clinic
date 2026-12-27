import { useId, type ReactNode } from 'react'

interface ControlProps {
  id: string
  'aria-invalid': boolean
  'aria-describedby': string | undefined
}

interface FormFieldProps {
  label: string
  /** Validation messages for this field. */
  errors?: string[]
  /** For a control whose column or surroundings already say what it is. */
  hideLabel?: boolean
  children: (control: ControlProps) => ReactNode
}

/** The label and the validation messages around a control. */
export function FormField({ label, errors, hideLabel, children }: FormFieldProps) {
  const id = useId()
  const errorId = `${id}-error`
  const invalid = Boolean(errors?.length)

  return (
    <div className="flex min-w-0 flex-col gap-1">
      <label htmlFor={id} className={hideLabel ? 'sr-only' : 'text-small font-medium text-muted'}>
        {label}
      </label>
      {children({ id, 'aria-invalid': invalid, 'aria-describedby': invalid ? errorId : undefined })}
      {invalid && (
        <p id={errorId} className="text-small text-danger">
          {errors?.join(' ')}
        </p>
      )}
    </div>
  )
}
