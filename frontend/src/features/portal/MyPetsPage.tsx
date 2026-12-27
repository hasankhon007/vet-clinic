import { PawPrint } from 'lucide-react'
import { Link } from 'react-router'
import { EmptyState } from '../../shared/ui/EmptyState'
import { ErrorState } from '../../shared/ui/ErrorState'
import { LoadingState } from '../../shared/ui/LoadingState'
import { PageHeader } from '../../shared/ui/PageHeader'
import { linkClass, panelClass } from '../../shared/ui/styles'
import { usePetSearch } from '../pets/api'

export function MyPetsPage() {
  // The server lists the pets of the signed-in owner only.
  const pets = usePetSearch('')

  return (
    <>
      <PageHeader title="My pets" description="Choose a pet to see its visits, vaccinations and weight." />
      {pets.isPending && <LoadingState />}
      {pets.error && <ErrorState error={pets.error} onRetry={() => void pets.refetch()} />}
      {pets.data?.length === 0 && (
        <div className={`mt-4 px-panel ${panelClass}`}>
          <EmptyState message="You have no pets." />
        </div>
      )}
      {pets.data && pets.data.length > 0 && (
        <ul className="mt-4 grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
          {pets.data.map((pet) => (
            // The link covers the whole card, and its name stays the name of the pet.
            <li key={pet.id} className={`relative flex items-center gap-4 p-panel hover:bg-accent-soft ${panelClass}`}>
              <span aria-hidden="true" className="rounded-full bg-accent-soft p-3 text-accent">
                <PawPrint className="size-6" />
              </span>
              <div className="min-w-0 break-words">
                <Link to={`/my/pets/${pet.id}`} className={`${linkClass} text-section after:absolute after:inset-0`}>
                  {pet.name}
                </Link>
                <p className="text-muted">
                  {pet.species}, {pet.breed}
                </p>
              </div>
            </li>
          ))}
        </ul>
      )}
    </>
  )
}
