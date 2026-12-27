import { EmptyState } from '../../shared/ui/EmptyState'
import { ErrorState } from '../../shared/ui/ErrorState'
import { Fact, Facts } from '../../shared/ui/Facts'
import { LoadingState } from '../../shared/ui/LoadingState'
import { PageHeader } from '../../shared/ui/PageHeader'
import { panelClass } from '../../shared/ui/styles'
import { useOwnerSearch } from '../owners/api'

/** The owner record of the signed-in pet owner. The server lists that record alone. */
export function MyProfilePage() {
  const owners = useOwnerSearch('')
  const owner = owners.data?.[0]

  return (
    <>
      <PageHeader title="My profile" description="The details the clinic has for you. Ask the clinic to change them." />
      {owners.isPending && <LoadingState />}
      {owners.error && <ErrorState error={owners.error} onRetry={() => void owners.refetch()} />}
      {owners.data && !owner && (
        <div className={`mt-4 max-w-2xl px-panel ${panelClass}`}>
          <EmptyState message="There is no profile for this account." />
        </div>
      )}
      {owner && (
        <div className={`mt-4 max-w-2xl p-panel ${panelClass}`}>
          <Facts className="sm:grid-cols-2">
            <Fact label="Full name">{owner.fullName}</Fact>
            <Fact label="Phone">{owner.phone}</Fact>
            <Fact label="Email">{owner.email ?? 'None'}</Fact>
            <Fact label="Login">{owner.loginEmail}</Fact>
          </Facts>
        </div>
      )}
    </>
  )
}
