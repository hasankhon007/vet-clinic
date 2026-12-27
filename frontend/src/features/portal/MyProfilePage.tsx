import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { LoadingState } from '../../shared/ui/LoadingState'
import { useOwnerSearch } from '../owners/api'

/** The owner record of the signed-in pet owner. The server lists that record alone. */
export function MyProfilePage() {
  const owners = useOwnerSearch('')
  const owner = owners.data?.[0]

  return (
    <>
      <h1 className="text-2xl font-semibold">My profile</h1>
      {owners.isPending && <LoadingState />}
      {owners.error && (
        <div className="mt-4 flex flex-col items-start gap-2">
          <ErrorMessage message={owners.error.message} />
          <Button onClick={() => void owners.refetch()}>Try again</Button>
        </div>
      )}
      {owners.data && !owner && <p className="mt-4 text-slate-600">There is no profile for this account.</p>}
      {owner && (
        <dl className="mt-4 grid max-w-md grid-cols-[auto_1fr] gap-x-4 gap-y-1">
          <dt className="text-slate-600">Full name</dt>
          <dd>{owner.fullName}</dd>
          <dt className="text-slate-600">Phone</dt>
          <dd>{owner.phone}</dd>
          <dt className="text-slate-600">Email</dt>
          <dd>{owner.email ?? 'None'}</dd>
          <dt className="text-slate-600">Login</dt>
          <dd>{owner.loginEmail}</dd>
        </dl>
      )}
    </>
  )
}
