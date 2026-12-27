import { PageHeader } from '../../shared/ui/PageHeader'
import { NotFoundPage } from '../layout/NotFoundPage'
import { LoadedPet } from '../pets/LoadedPet'
import { PetFacts } from '../pets/PetFacts'
import { PetHistory } from '../pets/PetHistory'

export function MyPetPage() {
  return (
    <LoadedPet notFound={<NotFoundPage />}>
      {(pet) => (
        <>
          <PageHeader title={pet.name} />
          <PetFacts pet={pet} />
          <PetHistory key={pet.id} petId={pet.id} appointmentsPath="/my/appointments" />
        </>
      )}
    </LoadedPet>
  )
}
