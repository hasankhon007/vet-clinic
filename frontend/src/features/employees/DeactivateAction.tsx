import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Button } from '../../shared/ui/Button'
import { ConfirmDialog } from '../../shared/ui/ConfirmDialog'
import { deactivateEmployee, employeesKey } from './api'

interface DeactivateActionProps {
  id: string
  name: string
}

/** Deactivates an employee after a confirmation. */
export function DeactivateAction({ id, name }: DeactivateActionProps) {
  const queryClient = useQueryClient()
  const [confirming, setConfirming] = useState(false)

  const deactivate = useMutation({
    mutationFn: () => deactivateEmployee(id),
    onSuccess: async () => {
      await reload()
      setConfirming(false)
    },
    // A 409 can mean that somebody else has deactivated the employee.
    onError: () => void reload(),
  })

  function reload() {
    // The booking screens offer only active veterinarians.
    return Promise.all(
      [employeesKey, ['veterinarians']].map((queryKey) => queryClient.invalidateQueries({ queryKey })),
    )
  }

  return (
    <>
      <Button
        variant="danger"
        aria-label={`Deactivate ${name}`}
        onClick={() => {
          deactivate.reset()
          setConfirming(true)
        }}
      >
        Deactivate
      </Button>
      {confirming && (
        <ConfirmDialog
          variant="danger"
          title="Deactivate employee"
          error={deactivate.error}
          isPending={deactivate.isPending}
          onSubmit={() => deactivate.mutate()}
          onClose={() => setConfirming(false)}
        >
          <p>{name} will no longer be able to sign in. This cannot be undone.</p>
        </ConfirmDialog>
      )}
    </>
  )
}
