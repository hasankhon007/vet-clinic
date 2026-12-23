import { useState, type SubmitEvent } from 'react'
import { Link, useSearchParams } from 'react-router'
import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { LoadingState } from '../../shared/ui/LoadingState'
import { TextField } from '../../shared/ui/TextField'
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
      <div className="flex flex-wrap items-center justify-between gap-4">
        <h1 className="text-2xl font-semibold">Owners</h1>
        {user?.role === 'Administrator' && (
          <Link to="/owners/new" className="text-teal-700 underline">
            New owner
          </Link>
        )}
      </div>

      <SearchForm
        key={search}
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
      {owners.error && (
        <div className="mt-4 flex flex-col items-start gap-2">
          <ErrorMessage message={owners.error.message} />
          <Button onClick={() => void owners.refetch()}>Try again</Button>
        </div>
      )}
      {owners.data?.length === 0 && (
        <p className="mt-4 text-slate-600">{search ? `No owners match “${search}”.` : 'There are no owners yet.'}</p>
      )}
      {owners.data && owners.data.length > 0 && (
        <div className="mt-4 overflow-x-auto">
          <table className="w-full text-left">
            <thead>
              <tr className="border-b border-slate-300">
                <th scope="col" className="py-2 pr-4">Name</th>
                <th scope="col" className="py-2 pr-4">Phone</th>
                <th scope="col" className="py-2">Email</th>
              </tr>
            </thead>
            <tbody>
              {owners.data.map((owner) => (
                <tr key={owner.id} className="border-b border-slate-200">
                  <td className="py-2 pr-4">
                    <Link to={`/owners/${owner.id}`} className="text-teal-700 underline">
                      {owner.fullName}
                    </Link>
                  </td>
                  <td className="py-2 pr-4">{owner.phone}</td>
                  <td className="py-2">{owner.email}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </>
  )
}

function SearchForm({ search, onSearch }: { search: string; onSearch: (text: string) => void }) {
  const [text, setText] = useState(search)

  function submit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault()
    onSearch(text.trim())
  }

  return (
    <form role="search" onSubmit={submit} className="mt-4 flex flex-wrap items-end gap-4">
      <TextField
        label="Name, or full phone number with +"
        type="search"
        value={text}
        onChange={(event) => setText(event.target.value)}
      />
      <Button type="submit">Search</Button>
    </form>
  )
}
