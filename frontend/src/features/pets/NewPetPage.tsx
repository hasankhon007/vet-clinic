import { LoadedOwner } from '../owners/LoadedOwner'
import { PetForm } from './PetForm'

/** A new pet of the owner named in the address. */
export function NewPetPage() {
  return (
    <>
      <h1 className="text-2xl font-semibold">New pet</h1>
      <LoadedOwner>
        {(owner) => (
          <>
            <p className="mt-2 text-slate-600">Owner: {owner.fullName}</p>
            <PetForm key={owner.id} ownerId={owner.id} />
          </>
        )}
      </LoadedOwner>
    </>
  )
}
