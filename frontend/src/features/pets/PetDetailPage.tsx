import { Link } from 'react-router'
import { DeleteAction } from '../../shared/ui/DeleteAction'
import { DeletedNotice } from '../../shared/ui/DeletedNotice'
import { useCurrentUser } from '../auth/api'
import { deletePet, petsKey } from './api'
import { LoadedPet } from './LoadedPet'
import { PetHistory } from './PetHistory'

export function PetDetailPage() {
  const { data: user } = useCurrentUser()

  return (
    <LoadedPet>
      {(pet) => (
        <>
          <div className="flex flex-wrap items-center justify-between gap-4">
            <h1 className="text-2xl font-semibold">{pet.name}</h1>
            {user?.role === 'Administrator' && !pet.isDeleted && (
              <div className="flex flex-wrap items-center gap-4">
                <Link to={`/pets/${pet.id}/edit`} className="text-teal-700 underline">
                  Edit
                </Link>
                <DeleteAction
                  key={pet.id}
                  title="Delete pet"
                  warning={`${pet.name} will leave the lists and search. Past appointments stay readable. This cannot be undone.`}
                  deleteRecord={() => deletePet(pet.id)}
                  queryKeys={[petsKey]}
                />
              </div>
            )}
          </div>
          {pet.isDeleted && <DeletedNotice message="This pet is deleted." />}
          <dl className="mt-4 grid max-w-md grid-cols-[auto_1fr] gap-x-4 gap-y-1">
            <dt className="text-slate-600">Owner</dt>
            <dd>
              <Link to={`/owners/${pet.ownerId}`} className="text-teal-700 underline">
                {pet.ownerName}
              </Link>
            </dd>
            <dt className="text-slate-600">Species</dt>
            <dd>{pet.species}</dd>
            <dt className="text-slate-600">Breed</dt>
            <dd>{pet.breed}</dd>
            <dt className="text-slate-600">Sex</dt>
            <dd>{pet.sex}</dd>
            <dt className="text-slate-600">Date of birth</dt>
            <dd>{pet.dateOfBirth}</dd>
            <dt className="text-slate-600">Coloring</dt>
            <dd>{pet.coloring}</dd>
            <dt className="text-slate-600">Chip number</dt>
            <dd>{pet.chipNumber ?? 'None'}</dd>
          </dl>
          <PetHistory key={pet.id} petId={pet.id} />
        </>
      )}
    </LoadedPet>
  )
}
