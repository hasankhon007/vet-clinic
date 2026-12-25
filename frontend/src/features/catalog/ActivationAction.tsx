import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'

interface ActivationActionProps {
  /** Names the item in the labels of the buttons. */
  name: string
  isActive: boolean
  setActive: (active: boolean) => Promise<unknown>
  /** The list that shows the item. */
  queryKey: readonly string[]
}

const actionClass = 'text-teal-700 underline disabled:opacity-50'

/** Deactivates an item after a confirmation, or activates it again. */
export function ActivationAction({ name, isActive, setActive, queryKey }: ActivationActionProps) {
  const queryClient = useQueryClient()
  const [confirming, setConfirming] = useState(false)

  const change = useMutation({
    mutationFn: setActive,
    onSuccess: () => queryClient.invalidateQueries({ queryKey }),
    onSettled: () => setConfirming(false),
  })

  return (
    <div className="flex flex-col items-start gap-1">
      {change.error && <ErrorMessage message={change.error.message} />}
      {!isActive ? (
        <button
          type="button"
          aria-label={`Activate ${name}`}
          className={actionClass}
          disabled={change.isPending}
          onClick={() => change.mutate(true)}
        >
          Activate
        </button>
      ) : confirming ? (
        <div role="group" aria-label={`Deactivate ${name}?`} className="flex flex-wrap gap-x-4">
          <span>Deactivate?</span>
          {/* Focused, because the button that was pressed is gone. */}
          <button
            type="button"
            autoFocus
            className={actionClass}
            disabled={change.isPending}
            onClick={() => change.mutate(false)}
          >
            Yes, deactivate
          </button>
          <button
            type="button"
            className={actionClass}
            disabled={change.isPending}
            onClick={() => setConfirming(false)}
          >
            Cancel
          </button>
        </div>
      ) : (
        <button
          type="button"
          aria-label={`Deactivate ${name}`}
          className={actionClass}
          onClick={() => setConfirming(true)}
        >
          Deactivate
        </button>
      )}
    </div>
  )
}
