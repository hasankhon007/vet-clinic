import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { ApiError } from '../api/ApiError'
import { Button } from './Button'
import { ErrorMessage } from './ErrorMessage'
import { buttonClass, panelClass } from './styles'

interface FormCardProps {
  onSubmit: () => void
  /** Why the last attempt failed. Shown here unless it belongs to single fields. */
  error: Error | null
  isPending: boolean
  submitLabel?: string
  cancelTo: string
  children: ReactNode
}

/** The frame of every create and edit page: one width, and the buttons in one place. */
export function FormCard({ onSubmit, error, isPending, submitLabel = 'Save', cancelTo, children }: FormCardProps) {
  const hasFieldErrors = error instanceof ApiError && Object.keys(error.fieldErrors).length > 0

  return (
    // noValidate: the server validates, and its messages are shown next to the fields.
    <form
      noValidate
      onSubmit={(event) => {
        event.preventDefault()
        onSubmit()
      }}
      className={`mt-4 flex max-w-2xl flex-col gap-section p-panel ${panelClass}`}
    >
      {error && !hasFieldErrors && <ErrorMessage message={error.message} />}
      {children}
      <div className="flex flex-wrap items-center gap-2 border-t border-line pt-4">
        <Button type="submit" disabled={isPending}>
          {isPending ? 'Saving…' : submitLabel}
        </Button>
        <Link to={cancelTo} className={buttonClass('secondary')}>
          Cancel
        </Link>
      </div>
    </form>
  )
}
