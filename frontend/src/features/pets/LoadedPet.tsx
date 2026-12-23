import type { ReactNode } from 'react'
import { useParams } from 'react-router'
import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { LoadingState } from '../../shared/ui/LoadingState'
import { usePet, type Pet } from './api'

/** Loads the pet named in the address and shows the loading and error states until it is there. */
export function LoadedPet({ children }: { children: (pet: Pet) => ReactNode }) {
  const { id = '' } = useParams()
  const pet = usePet(id)

  if (pet.data) {
    return children(pet.data)
  }

  return pet.error ? (
    <div className="mt-4 flex flex-col items-start gap-2">
      <ErrorMessage message={pet.error.message} />
      <Button onClick={() => void pet.refetch()}>Try again</Button>
    </div>
  ) : (
    <LoadingState />
  )
}
