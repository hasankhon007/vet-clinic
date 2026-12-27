import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'

interface ActivationActionProps {
  /** Names the item in the labels of the buttons. */
  name: string
  isActive: boolean
  setActive: (active: boolean) => Promise<unknown>
  /** The list that shows the item. */
  queryKey: readonly string[]
}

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
    <div data-focus-scope className="flex flex-col items-start gap-1">
      {change.error && <ErrorMessage message={change.error.message} />}
      {!isActive ? (
        <Button
          variant="secondary"
          aria-label={`Activate ${name}`}
          disabled={change.isPending}
          onClick={() => change.mutate(true)}
        >
          Activate
        </Button>
      ) : confirming ? (
        <div role="group" aria-label={`Deactivate ${name}?`} className="flex flex-wrap items-center gap-2">
          <span className="font-medium">Deactivate?</span>
          {/* Focused, because the button that was pressed is gone. */}
          <Button variant="danger" autoFocus disabled={change.isPending} onClick={() => change.mutate(false)}>
            Yes, deactivate
          </Button>
          <Button variant="secondary" disabled={change.isPending} onClick={() => setConfirming(false)}>
            Cancel
          </Button>
        </div>
      ) : (
        <Button variant="danger" aria-label={`Deactivate ${name}`} onClick={() => setConfirming(true)}>
          Deactivate
        </Button>
      )}
    </div>
  )
}
