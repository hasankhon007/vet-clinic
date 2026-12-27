import { useId, useLayoutEffect, useRef, type ReactNode } from 'react'
import { Button } from './Button'
import { ErrorMessage } from './ErrorMessage'
import type { ButtonVariant } from './styles'

interface ConfirmDialogProps {
  /** Names the change. Also the label of the button that makes it. */
  title: string
  /** Why the last attempt failed. */
  error: Error | null
  isPending: boolean
  onSubmit: () => void
  onClose: () => void
  /** What the user should know or fill in before confirming. */
  children: ReactNode
  /** Danger for a change that removes or ends something. */
  variant?: ButtonVariant
}

/** Asks for confirmation of a change. */
export function ConfirmDialog({ title, error, isPending, onSubmit, onClose, children, variant = 'primary' }: ConfirmDialogProps) {
  const titleId = useId()
  const dialogRef = useRef<HTMLDialogElement>(null)

  // The browser keeps the focus inside a modal dialog and returns it to the pressed button on close. That needs a
  // layout effect, because the dialog must still be on the page when it is closed.
  useLayoutEffect(() => {
    const dialog = dialogRef.current
    dialog?.showModal()
    return () => {
      dialog?.close()
      // The page can have grown meanwhile and pushed the control that has the focus off the screen.
      requestAnimationFrame(() => document.activeElement?.scrollIntoView?.({ block: 'nearest' }))
    }
  }, [])

  return (
    <dialog
      ref={dialogRef}
      aria-labelledby={titleId}
      // The Escape key.
      onCancel={(event) => {
        event.preventDefault()
        onClose()
      }}
      className="m-auto w-[calc(100%-2rem)] max-w-md rounded-panel border border-line bg-surface p-panel backdrop:bg-black/40"
    >
      <form
        noValidate
        onSubmit={(event) => {
          event.preventDefault()
          onSubmit()
        }}
        className="flex flex-col gap-4"
      >
        <h2 id={titleId} className="text-section font-semibold">
          {title}
        </h2>
        {error && <ErrorMessage message={error.message} />}
        {children}
        <div className="flex flex-wrap items-center justify-end gap-2">
          <Button variant="secondary" disabled={isPending} onClick={onClose}>
            Back
          </Button>
          <Button type="submit" variant={variant} disabled={isPending}>
            {title}
          </Button>
        </div>
      </form>
    </dialog>
  )
}
