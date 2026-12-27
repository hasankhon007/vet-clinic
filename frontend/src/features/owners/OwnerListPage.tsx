import { Plus } from 'lucide-react'
import { Link, useSearchParams } from 'react-router'
import { EmptyState } from '../../shared/ui/EmptyState'
import { ErrorState } from '../../shared/ui/ErrorState'
import { LoadingState } from '../../shared/ui/LoadingState'
import { PageHeader } from '../../shared/ui/PageHeader'
import { SearchForm } from '../../shared/ui/SearchForm'
import { buttonClass, linkClass, panelClass } from '../../shared/ui/styles'
import { Table } from '../../shared/ui/Table'
import { useCurrentUser } from '../auth/api'
import { useOwnerSearch } from './api'

export function OwnerListPage() {
  // The search is kept in the address, so that going back from an owner shows the same result.
  const [params, setParams] = useSearchParams()
  const search = params.get('search') ?? ''
  const owners = useOwnerSearch(search)
  const { data: user } = useCurrentUser()

  return (
    <>
      <PageHeader
        title="Owners"
        actions={
          user?.role === 'Administrator' && (
            <Link to="/owners/new" className={buttonClass('primary')}>
              <Plus aria-hidden="true" className="size-4" />
              New owner
            </Link>
          )
        }
      />

      <SearchForm
        label="Name, or full phone number with +"
        search={search}
        onSearch={(text) => {
          if (text === search) {
            void owners.refetch()
          } else {
            setParams(text ? { search: text } : {})
          }
        }}
      />

      {owners.isPending && <LoadingState />}
      {owners.error && <ErrorState error={owners.error} onRetry={() => void owners.refetch()} />}
      {owners.data?.length === 0 && (
        <div className={`mt-4 px-panel ${panelClass}`}>
          <EmptyState message={search ? `No owners match “${search}”.` : 'There are no owners yet.'} />
        </div>
      )}
      {owners.data && owners.data.length > 0 && (
        <div className={`mt-4 ${panelClass}`}>
          <Table
            rows={owners.data}
            rowKey={(owner) => owner.id}
            columns={[
              {
                header: 'Name',
                cell: (owner) => (
                  <Link to={`/owners/${owner.id}`} className={linkClass}>
                    {owner.fullName}
                  </Link>
                ),
              },
              { header: 'Phone', cell: (owner) => <span className="whitespace-nowrap">{owner.phone}</span> },
              { header: 'Email', cell: (owner) => owner.email },
            ]}
          />
        </div>
      )}
    </>
  )
}
