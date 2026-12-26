import { Link } from 'react-router'
import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { LoadingState } from '../../shared/ui/LoadingState'
import { useCurrentUser } from '../auth/api'
import { useOwnerPets } from './api'
import { PetTable } from './PetTable'

/** The pets of one owner, shown on the page of that owner. */
export function OwnerPets({ ownerId }: { ownerId: string }) {
  const pets = useOwnerPets(ownerId)
  const { data: user } = useCurrentUser()

  return (
    <section aria-labelledby="owner-pets" className="mt-8">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <h2 id="owner-pets" className="text-xl font-semibold">Pets</h2>
        {user?.role === 'Administrator' && (
          <Link to={`/owners/${ownerId}/pets/new`} className="text-teal-700 underline">
            Add pet
          </Link>
        )}
      </div>

      {pets.isPending && <LoadingState />}
      {pets.error && (
        <div className="mt-4 flex flex-col items-start gap-2">
          <ErrorMessage message={pets.error.message} />
          <Button onClick={() => void pets.refetch()}>Try again</Button>
        </div>
      )}
      {pets.data?.length === 0 && <p className="mt-4 text-slate-600">This owner has no pets yet.</p>}
      {pets.data && pets.data.length > 0 && <PetTable pets={pets.data} />}
    </section>
  )
}
