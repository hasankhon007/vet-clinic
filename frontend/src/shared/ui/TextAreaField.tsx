import { useId, type TextareaHTMLAttributes } from 'react'

interface TextAreaFieldProps extends Omit<TextareaHTMLAttributes<HTMLTextAreaElement>, 'id' | 'className'> {
  label: string
  /** Validation messages for this field. */
  errors?: string[]
}

export function TextAreaField({ label, errors, ...textarea }: TextAreaFieldProps) {
  const id = useId()
  const errorId = `${id}-error`
  const invalid = Boolean(errors?.length)

  return (
    <div className="flex flex-col gap-1">
      <label htmlFor={id} className="text-sm font-medium text-slate-700">
        {label}
      </label>
      <textarea
        rows={3}
        {...textarea}
        id={id}
        aria-invalid={invalid}
        aria-describedby={invalid ? errorId : undefined}
        className="rounded border border-slate-300 px-3 py-2 aria-invalid:border-red-600"
      />
      {invalid && (
        <p id={errorId} className="text-sm text-red-700">
          {errors?.join(' ')}
        </p>
      )}
    </div>
  )
}
