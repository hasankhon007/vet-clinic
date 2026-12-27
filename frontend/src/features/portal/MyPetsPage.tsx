import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { LoadingState } from '../../shared/ui/LoadingState'
import { usePetSearch } from '../pets/api'
import { PetTable } from '../pets/PetTable'

export function MyPetsPage() {
  // The server lists the pets of the signed-in owner only.
  const pets = usePetSearch('')

  return (
    <>
      <h1 className="text-2xl font-semibold">My pets</h1>
      {pets.isPending && <LoadingState />}
      {pets.error && (
        <div className="mt-4 flex flex-col items-start gap-2">
          <ErrorMessage message={pets.error.message} />
          <Button onClick={() => void pets.refetch()}>Try again</Button>
        </div>
      )}
      {pets.data?.length === 0 && <p className="mt-4 text-slate-600">You have no pets.</p>}
      {pets.data && pets.data.length > 0 && <PetTable pets={pets.data} basePath="/my/pets" />}
    </>
  )
}
