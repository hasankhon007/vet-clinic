import { Link } from 'react-router'
import { DeleteAction } from '../../shared/ui/DeleteAction'
import { DeletedNotice } from '../../shared/ui/DeletedNotice'
import { useCurrentUser } from '../auth/api'
import { petsKey } from '../pets/api'
import { OwnerPets } from '../pets/OwnerPets'
import { deleteOwner, ownersKey } from './api'
import { CreateLoginForm } from './CreateLoginForm'
import { LoadedOwner } from './LoadedOwner'

export function OwnerDetailPage() {
  const { data: user } = useCurrentUser()
  const isAdministrator = user?.role === 'Administrator'

  return (
    <LoadedOwner>
      {(owner) => (
        <>
          <div className="flex flex-wrap items-center justify-between gap-4">
            <h1 className="text-2xl font-semibold">{owner.fullName}</h1>
            {isAdministrator && !owner.isDeleted && (
              <div className="flex flex-wrap items-center gap-4">
                <Link to={`/owners/${owner.id}/edit`} className="text-teal-700 underline">
                  Edit
                </Link>
                <DeleteAction
                  key={owner.id}
                  title="Delete owner"
                  warning={`${owner.fullName} and all their pets will leave the lists and search, and a login of this owner stops working. Past appointments stay readable. This cannot be undone.`}
                  deleteRecord={() => deleteOwner(owner.id)}
                  queryKeys={[ownersKey, petsKey]}
                />
              </div>
            )}
          </div>
          {owner.isDeleted && <DeletedNotice message="This owner and their pets are deleted." />}
          <dl className="mt-4 grid max-w-md grid-cols-[auto_1fr] gap-x-4 gap-y-1">
            <dt className="text-slate-600">Phone</dt>
            <dd>{owner.phone}</dd>
            <dt className="text-slate-600">Email</dt>
            <dd>{owner.email ?? 'None'}</dd>
            <dt className="text-slate-600">Login</dt>
            <dd>{owner.loginEmail ?? 'No login'}</dd>
          </dl>
          {!owner.isDeleted && <OwnerPets key={`pets-${owner.id}`} ownerId={owner.id} />}
          {isAdministrator && !owner.isDeleted && !owner.loginEmail && (
            <CreateLoginForm key={`login-${owner.id}`} ownerId={owner.id} />
          )}
        </>
      )}
    </LoadedOwner>
  )
}
