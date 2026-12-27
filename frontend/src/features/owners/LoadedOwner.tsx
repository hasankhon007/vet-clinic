import type { ReactNode } from 'react'
import { useParams } from 'react-router'
import { ErrorState } from '../../shared/ui/ErrorState'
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
    <ErrorState error={owner.error} onRetry={() => void owner.refetch()} />
  ) : (
    <LoadingState />
  )
}
