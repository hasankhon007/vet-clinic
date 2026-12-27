import { PageHeader } from '../../shared/ui/PageHeader'
import { LoadedPet } from './LoadedPet'
import { PetForm } from './PetForm'

export function EditPetPage() {
  return (
    <>
      <PageHeader title="Edit pet" />
      <LoadedPet>{(pet) => <PetForm key={pet.id} ownerId={pet.ownerId} pet={pet} />}</LoadedPet>
    </>
  )
}
