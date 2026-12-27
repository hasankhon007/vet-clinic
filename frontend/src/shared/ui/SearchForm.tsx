import { Search } from 'lucide-react'
import { useState, type SubmitEvent } from 'react'
import { Button } from './Button'
import { panelClass } from './styles'
import { TextField } from './TextField'

interface SearchFormProps {
  label: string
  /** The text that is searched for now. */
  search: string
  onSearch: (text: string) => void
}

export function SearchForm({ label, search, onSearch }: SearchFormProps) {
  const [text, setText] = useState(search)
  // Follows the address, for example on the back button, without replacing the form and so losing the focus.
  const [shown, setShown] = useState(search)
  if (shown !== search) {
    setShown(search)
    setText(search)
  }

  function submit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault()
    onSearch(text.trim())
  }

  return (
    <form role="search" onSubmit={submit} className={`mt-4 flex flex-wrap items-end gap-2 p-4 ${panelClass}`}>
      <div className="min-w-64 flex-1">
        <TextField label={label} type="search" value={text} onChange={(event) => setText(event.target.value)} />
      </div>
      <Button type="submit" variant="secondary">
        <Search aria-hidden="true" className="size-4" />
        Search
      </Button>
    </form>
  )
}
