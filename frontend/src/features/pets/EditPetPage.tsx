import { LoadedPet } from './LoadedPet'
import { PetForm } from './PetForm'

export function EditPetPage() {
  return (
    <>
      <h1 className="text-2xl font-semibold">Edit pet</h1>
      <LoadedPet>{(pet) => <PetForm key={pet.id} ownerId={pet.ownerId} pet={pet} />}</LoadedPet>
    </>
  )
}
