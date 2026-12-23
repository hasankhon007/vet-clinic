import { useId, type SelectHTMLAttributes } from 'react'

interface SelectFieldProps extends Omit<SelectHTMLAttributes<HTMLSelectElement>, 'id' | 'className'> {
  label: string
  /** Validation messages for this field. */
  errors?: string[]
}

export function SelectField({ label, errors, ...select }: SelectFieldProps) {
  const id = useId()
  const errorId = `${id}-error`
  const invalid = Boolean(errors?.length)

  return (
    <div className="flex flex-col gap-1">
      <label htmlFor={id} className="text-sm font-medium text-slate-700">
        {label}
      </label>
      <select
        {...select}
        id={id}
        aria-invalid={invalid}
        aria-describedby={invalid ? errorId : undefined}
        className="rounded border border-slate-300 bg-white px-3 py-2 aria-invalid:border-red-600"
      />
      {invalid && (
        <p id={errorId} className="text-sm text-red-700">
          {errors?.join(' ')}
        </p>
      )}
    </div>
  )
}
