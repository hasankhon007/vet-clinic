import { PageHeader } from '../../shared/ui/PageHeader'
import { LoadedOwner } from '../owners/LoadedOwner'
import { PetForm } from './PetForm'

/** A new pet of the owner named in the address. */
export function NewPetPage() {
  return (
    <>
      <PageHeader title="New pet" />
      <LoadedOwner>
        {(owner) => (
          <>
            <p className="mt-2 text-muted">Owner: {owner.fullName}</p>
            <PetForm key={owner.id} ownerId={owner.id} />
          </>
        )}
      </LoadedOwner>
    </>
  )
}
