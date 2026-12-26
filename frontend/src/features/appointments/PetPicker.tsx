import { useState } from 'react'
import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { LoadingState } from '../../shared/ui/LoadingState'
import { TextField } from '../../shared/ui/TextField'
import { usePet, usePetSearch, type Pet } from '../pets/api'

interface PetPickerProps {
  /** The chosen pet, or null. */
  petId: string | null
  onChange: (petId: string | null) => void
  /** Validation messages for the choice. */
  errors?: string[]
}

/** Finds a pet by name or chip number and chooses it. It is not a form, so that it can be part of one. */
export function PetPicker({ petId, onChange, errors }: PetPickerProps) {
  return (
    <fieldset className="flex flex-col gap-2">
      <legend className="text-sm font-medium text-slate-700">Pet</legend>
      {petId ? <ChosenPet petId={petId} onClear={() => onChange(null)} /> : <PetChoice onChoose={onChange} />}
      {errors && errors.length > 0 && <p className="text-sm text-red-700">{errors.join(' ')}</p>}
    </fieldset>
  )
}

function ChosenPet({ petId, onClear }: { petId: string; onClear: () => void }) {
  const pet = usePet(petId)

  return (
    <div className="flex flex-wrap items-center gap-4">
      {pet.data && <span>{describe(pet.data)}</span>}
      {pet.isPending && <LoadingState />}
      {pet.error && <ErrorMessage message={pet.error.message} />}
      <Button onClick={onClear}>Change pet</Button>
    </div>
  )
}

function PetChoice({ onChoose }: { onChoose: (petId: string) => void }) {
  const [text, setText] = useState('')
  const [search, setSearch] = useState<string | null>(null)

  return (
    <>
      <div className="flex flex-wrap items-end gap-4">
        <TextField
          label="Pet name, or full chip number"
          type="search"
          value={text}
          onChange={(event) => setText(event.target.value)}
          onKeyDown={(event) => {
            // Enter searches and does not submit the form around the picker.
            if (event.key === 'Enter') {
              event.preventDefault()
              setSearch(text.trim())
            }
          }}
        />
        <Button onClick={() => setSearch(text.trim())}>Find pet</Button>
      </div>
      {search !== null && <PetResults search={search} onChoose={onChoose} />}
    </>
  )
}

function PetResults({ search, onChoose }: { search: string; onChoose: (petId: string) => void }) {
  const pets = usePetSearch(search)

  if (pets.error) {
    return (
      <div className="flex flex-col items-start gap-2">
        <ErrorMessage message={pets.error.message} />
        <Button onClick={() => void pets.refetch()}>Try again</Button>
      </div>
    )
  }

  if (!pets.data) {
    return <LoadingState />
  }

  if (pets.data.length === 0) {
    return <p className="text-slate-600">No pets found.</p>
  }

  return (
    <ul aria-label="Matching pets" className="flex flex-col items-start gap-1">
      {pets.data.map((pet) => (
        <li key={pet.id}>
          <button type="button" onClick={() => onChoose(pet.id)} className="text-teal-700 underline">
            {describe(pet)}
          </button>
        </li>
      ))}
    </ul>
  )
}

// The owner tells apart pets with the same name.
function describe(pet: Pet): string {
  return `${pet.name} (${pet.species}, ${pet.breed}), owner ${pet.ownerName}`
}
