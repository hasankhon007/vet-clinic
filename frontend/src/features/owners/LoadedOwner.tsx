import type { ReactNode } from 'react'
import { useParams } from 'react-router'
import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { LoadingState } from '../../shared/ui/LoadingState'
import { useOwner, type Owner } from './api'

/** Loads the owner named in the address and shows the loading and error states until it is there. */
export function LoadedOwner({ children }: { children: (owner: Owner) => ReactNode }) {
  const { id = '' } = useParams()
  const owner = useOwner(id)

  if (owner.data) {
    return children(owner.data)
  }

  return owner.error ? (
    <div className="mt-4 flex flex-col items-start gap-2">
      <ErrorMessage message={owner.error.message} />
      <Button onClick={() => void owner.refetch()}>Try again</Button>
    </div>
  ) : (
    <LoadingState />
  )
}
