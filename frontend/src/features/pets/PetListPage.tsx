import { useSearchParams } from 'react-router'
import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { LoadingState } from '../../shared/ui/LoadingState'
import { SearchForm } from '../../shared/ui/SearchForm'
import { usePetSearch } from './api'
import { PetTable } from './PetTable'

export function PetListPage() {
  // The search is kept in the address, so that going back from a pet shows the same result.
  const [params, setParams] = useSearchParams()
  const search = params.get('search') ?? ''
  const pets = usePetSearch(search)

  return (
    <>
      <h1 className="text-2xl font-semibold">Pets</h1>

      <SearchForm
        key={search}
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
      {pets.error && (
        <div className="mt-4 flex flex-col items-start gap-2">
          <ErrorMessage message={pets.error.message} />
          <Button onClick={() => void pets.refetch()}>Try again</Button>
        </div>
      )}
      {pets.data?.length === 0 && (
        <p className="mt-4 text-slate-600">{search ? `No pets match “${search}”.` : 'There are no pets yet.'}</p>
      )}
      {pets.data && pets.data.length > 0 && <PetTable pets={pets.data} showOwner />}
    </>
  )
}
