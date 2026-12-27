import { useSearchParams } from 'react-router'
import { EmptyState } from '../../shared/ui/EmptyState'
import { ErrorState } from '../../shared/ui/ErrorState'
import { LoadingState } from '../../shared/ui/LoadingState'
import { PageHeader } from '../../shared/ui/PageHeader'
import { SearchForm } from '../../shared/ui/SearchForm'
import { panelClass } from '../../shared/ui/styles'
import { usePetSearch } from './api'
import { PetTable } from './PetTable'

export function PetListPage() {
  // The search is kept in the address, so that going back from a pet shows the same result.
  const [params, setParams] = useSearchParams()
  const search = params.get('search') ?? ''
  const pets = usePetSearch(search)

  return (
    <>
      <PageHeader title="Pets" />

      <SearchForm
        label="Name, or full chip number"
        search={search}
        onSearch={(text) => {
          if (text === search) {
            void pets.refetch()
          } else {
            setParams(text ? { search: text } : {})
          }
        }}
      />

      {pets.isPending && <LoadingState />}
      {pets.error && <ErrorState error={pets.error} onRetry={() => void pets.refetch()} />}
      {pets.data?.length === 0 && (
        <div className={`mt-4 px-panel ${panelClass}`}>
          <EmptyState message={search ? `No pets match “${search}”.` : 'There are no pets yet.'} />
        </div>
      )}
      {pets.data && pets.data.length > 0 && (
        <div className={`mt-4 ${panelClass}`}>
          <PetTable pets={pets.data} showOwner />
        </div>
      )}
    </>
  )
}
