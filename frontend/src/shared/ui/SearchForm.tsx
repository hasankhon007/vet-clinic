import { useState, type SubmitEvent } from 'react'
import { Button } from './Button'
import { TextField } from './TextField'

interface SearchFormProps {
  label: string
  /** The text that is searched for now. */
  search: string
  onSearch: (text: string) => void
}

export function SearchForm({ label, search, onSearch }: SearchFormProps) {
  const [text, setText] = useState(search)

  function submit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault()
    onSearch(text.trim())
  }

  return (
    <form role="search" onSubmit={submit} className="mt-4 flex flex-wrap items-end gap-4">
      <TextField label={label} type="search" value={text} onChange={(event) => setText(event.target.value)} />
      <Button type="submit">Search</Button>
    </form>
  )
}
