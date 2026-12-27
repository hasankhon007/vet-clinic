import { Pencil } from 'lucide-react'
import { Link } from 'react-router'
import { DeleteAction } from '../../shared/ui/DeleteAction'
import { DeletedNotice } from '../../shared/ui/DeletedNotice'
import { Fact } from '../../shared/ui/Facts'
import { PageHeader } from '../../shared/ui/PageHeader'
import { buttonClass, linkClass } from '../../shared/ui/styles'
import { useCurrentUser } from '../auth/api'
import { deletePet, petsKey } from './api'
import { LoadedPet } from './LoadedPet'
import { PetFacts } from './PetFacts'
import { PetHistory } from './PetHistory'

export function PetDetailPage() {
  const { data: user } = useCurrentUser()

  return (
    <LoadedPet>
      {(pet) => (
        <>
          <PageHeader
            title={pet.name}
            actions={
              user?.role === 'Administrator' &&
              !pet.isDeleted && (
                <>
                  <Link to={`/pets/${pet.id}/edit`} className={buttonClass('secondary')}>
                    <Pencil aria-hidden="true" className="size-4" />
                    Edit
                  </Link>
                  <DeleteAction
                    key={pet.id}
                    title="Delete pet"
                    warning={`${pet.name} will leave the lists and search. Past appointments stay readable. This cannot be undone.`}
                    deleteRecord={() => deletePet(pet.id)}
                    queryKeys={[petsKey]}
                  />
                </>
              )
            }
          />
          {pet.isDeleted && <DeletedNotice message="This pet is deleted." />}
          <PetFacts pet={pet}>
            <Fact label="Owner">
              <Link to={`/owners/${pet.ownerId}`} className={linkClass}>
                {pet.ownerName}
              </Link>
            </Fact>
          </PetFacts>
          <PetHistory key={pet.id} petId={pet.id} />
        </>
      )}
    </LoadedPet>
  )
}
