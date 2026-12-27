import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Button } from './Button'
import { ConfirmDialog } from './ConfirmDialog'

interface DeleteActionProps {
  /** Names the action, such as "Delete pet". */
  title: string
  /** What the user should know before confirming. */
  warning: string
  deleteRecord: () => Promise<unknown>
  /** The queries that show the record. Once they are loaded again, the page shows it as deleted. */
  queryKeys: (readonly string[])[]
}

/** Deletes a record after a confirmation. */
export function DeleteAction({ title, warning, deleteRecord, queryKeys }: DeleteActionProps) {
  const queryClient = useQueryClient()
  const [confirming, setConfirming] = useState(false)

  const remove = useMutation({
    mutationFn: deleteRecord,
    onSuccess: async () => {
      await reload()
      setConfirming(false)
    },
    // A 409 can mean that somebody else changed or deleted the record.
    onError: () => void reload(),
  })

  function reload() {
    return Promise.all(queryKeys.map((queryKey) => queryClient.invalidateQueries({ queryKey })))
  }

  return (
    <>
      <Button
        variant="danger"
        onClick={() => {
          remove.reset()
          setConfirming(true)
        }}
      >
        {title}
      </Button>
      {confirming && (
        <ConfirmDialog
          variant="danger"
          title={title}
          error={remove.error}
          isPending={remove.isPending}
          onSubmit={() => remove.mutate()}
          onClose={() => setConfirming(false)}
        >
          <p>{warning}</p>
        </ConfirmDialog>
      )}
    </>
  )
}
