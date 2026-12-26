import { Link } from 'react-router'
import { useCurrentUser } from '../auth/api'
import { OwnerPets } from '../pets/OwnerPets'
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
            {isAdministrator && (
              <Link to={`/owners/${owner.id}/edit`} className="text-teal-700 underline">
                Edit
              </Link>
            )}
          </div>
          <dl className="mt-4 grid max-w-md grid-cols-[auto_1fr] gap-x-4 gap-y-1">
            <dt className="text-slate-600">Phone</dt>
            <dd>{owner.phone}</dd>
            <dt className="text-slate-600">Email</dt>
            <dd>{owner.email ?? 'None'}</dd>
            <dt className="text-slate-600">Login</dt>
            <dd>{owner.loginEmail ?? 'No login'}</dd>
          </dl>
          <OwnerPets key={owner.id} ownerId={owner.id} />
          {isAdministrator && !owner.loginEmail && <CreateLoginForm key={owner.id} ownerId={owner.id} />}
        </>
      )}
    </LoadedOwner>
  )
}
