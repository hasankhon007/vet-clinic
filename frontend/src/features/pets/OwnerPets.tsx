import { Plus } from 'lucide-react'
import { Link } from 'react-router'
import { EmptyState } from '../../shared/ui/EmptyState'
import { ErrorState } from '../../shared/ui/ErrorState'
import { LoadingState } from '../../shared/ui/LoadingState'
import { Panel } from '../../shared/ui/Panel'
import { buttonClass } from '../../shared/ui/styles'
import { useCurrentUser } from '../auth/api'
import { useOwnerPets } from './api'
import { PetTable } from './PetTable'

/** The pets of one owner, shown on the page of that owner. */
export function OwnerPets({ ownerId }: { ownerId: string }) {
  const pets = useOwnerPets(ownerId)
  const { data: user } = useCurrentUser()

  return (
    <Panel
      id="owner-pets"
      title="Pets"
      actions={
        user?.role === 'Administrator' && (
          <Link to={`/owners/${ownerId}/pets/new`} className={buttonClass('primary')}>
            <Plus aria-hidden="true" className="size-4" />
            Add pet
          </Link>
        )
      }
    >
      {pets.isPending && <LoadingState />}
      {pets.error && <ErrorState error={pets.error} onRetry={() => void pets.refetch()} />}
      {pets.data?.length === 0 && <EmptyState message="This owner has no pets yet." />}
      {pets.data && pets.data.length > 0 && (
        <div className="mt-2 -mx-3">
          <PetTable pets={pets.data} labelledBy="owner-pets" />
        </div>
      )}
    </Panel>
  )
}
