import { useId, useLayoutEffect, useRef, type ReactNode } from 'react'
import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'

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
}

/** Asks for confirmation of a change. */
export function ConfirmDialog({ title, error, isPending, onSubmit, onClose, children }: ConfirmDialogProps) {
  const titleId = useId()
  const dialogRef = useRef<HTMLDialogElement>(null)

  // The browser keeps the focus inside a modal dialog and returns it to the pressed button on close. That needs a
  // layout effect, because the dialog must still be on the page when it is closed.
  useLayoutEffect(() => {
    const dialog = dialogRef.current
    dialog?.showModal()
    return () => dialog?.close()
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
      className="m-auto w-full max-w-md rounded p-6 backdrop:bg-black/40"
    >
      <form
        noValidate
        onSubmit={(event) => {
          event.preventDefault()
          onSubmit()
        }}
        className="flex flex-col gap-4"
      >
        <h2 id={titleId} className="text-xl font-semibold">
          {title}
        </h2>
        {error && <ErrorMessage message={error.message} />}
        {children}
        <div className="flex flex-wrap items-center gap-4">
          <Button type="submit" disabled={isPending}>
            {title}
          </Button>
          <button
            type="button"
            className="text-teal-700 underline disabled:opacity-50"
            disabled={isPending}
            onClick={onClose}
          >
            Back
          </button>
        </div>
      </form>
    </dialog>
  )
}
