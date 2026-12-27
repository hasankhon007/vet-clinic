import { useState, type ReactNode } from 'react'
import { ApiError } from '../../shared/api/ApiError'
import { ConfirmDialog } from '../../shared/ui/ConfirmDialog'
import type { ButtonVariant } from '../../shared/ui/styles'
import { TextAreaField } from '../../shared/ui/TextAreaField'

interface ReasonDialogProps {
  /** Names the change. Also the label of the button that makes it. */
  title: string
  /** Why the last attempt failed. */
  error: Error | null
  isPending: boolean
  onSubmit: (reason: string) => void
  onClose: () => void
  /** What the user should know before confirming, shown above the reason. */
  children?: ReactNode
  variant?: ButtonVariant
}

/** Asks for the reason of a change, which also confirms it. */
export function ReasonDialog({ title, error, isPending, onSubmit, onClose, children, variant }: ReasonDialogProps) {
  const [reason, setReason] = useState('')
  const [missing, setMissing] = useState(false)

  const reasonErrors = missing
    ? ['Reason is required.']
    : error instanceof ApiError
      ? error.fieldErrors.reason
      : undefined

  function submit() {
    const isBlank = reason.trim() === ''
    setMissing(isBlank)
    if (!isBlank) {
      onSubmit(reason)
    }
  }

  return (
    <ConfirmDialog
      title={title}
      variant={variant}
      error={reasonErrors ? null : error}
      isPending={isPending}
      onSubmit={submit}
      onClose={onClose}
    >
      {children}
      <TextAreaField
        label="Reason"
        required
        value={reason}
        onChange={(event) => setReason(event.target.value)}
        errors={reasonErrors}
      />
    </ConfirmDialog>
  )
}
