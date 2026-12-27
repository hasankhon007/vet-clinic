import type { ReactNode } from 'react'
import { useParams } from 'react-router'
import { ApiError } from '../../shared/api/ApiError'
import { ErrorState } from '../../shared/ui/ErrorState'
import { LoadingState } from '../../shared/ui/LoadingState'
import { usePet, type Pet } from './api'

interface LoadedPetProps {
  children: (pet: Pet) => ReactNode
  /** Shown instead of the message of the server when there is no such pet. */
  notFound?: ReactNode
}

/** Loads the pet named in the address and shows the loading and error states until it is there. */
export function LoadedPet({ children, notFound }: LoadedPetProps) {
  const { id = '' } = useParams()
  const pet = usePet(id)

  if (notFound && pet.error instanceof ApiError && pet.error.status === 404) {
    return notFound
  }

  if (pet.data) {
    return children(pet.data)
  }

  return pet.error ? (
    <ErrorState error={pet.error} onRetry={() => void pet.refetch()} />
  ) : (
    <LoadingState />
  )
}
