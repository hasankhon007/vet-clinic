import { useState } from 'react'
import { Button } from '../../shared/ui/Button'
import { EmptyState } from '../../shared/ui/EmptyState'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { ErrorState } from '../../shared/ui/ErrorState'
import { LoadingState } from '../../shared/ui/LoadingState'
import { linkClass } from '../../shared/ui/styles'
import { TextField } from '../../shared/ui/TextField'
import { usePet, usePetSearch, type Pet } from '../pets/api'

interface PetPickerProps {
  /** The chosen pet, or null. */
  petId: string | null
  onChange: (petId: string | null) => void
  /** Validation messages for the choice. */
  errors?: string[]
  /** In the filter bar the label of the search field is enough to see what it is. */
  compact?: boolean
}

/** Finds a pet by name or chip number and chooses it. It is not a form, so that it can be part of one. */
export function PetPicker({ petId, onChange, errors, compact }: PetPickerProps) {
  return (
    <fieldset data-focus-scope className="flex min-w-0 flex-col gap-2">
      <legend className={compact ? 'sr-only' : 'mb-1 font-semibold'}>Pet</legend>
      {petId ? (
        <ChosenPet petId={petId} compact={compact} onClear={() => onChange(null)} />
      ) : (
        <PetChoice onChoose={onChange} />
      )}
      {errors && errors.length > 0 && <p className="text-small text-danger">{errors.join(' ')}</p>}
    </fieldset>
  )
}

function ChosenPet({ petId, compact, onClear }: { petId: string; compact?: boolean; onClear: () => void }) {
  const pet = usePet(petId)

  return (
    <div className={`flex flex-wrap items-center gap-3 ${compact ? 'pt-6' : ''}`}>
      {pet.data && <span>{describe(pet.data)}</span>}
      {pet.isPending && <LoadingState />}
      {pet.error && <ErrorMessage message={pet.error.message} />}
      <Button variant="secondary" onClick={onClear}>
        Change pet
      </Button>
    </div>
  )
}

function PetChoice({ onChoose }: { onChoose: (petId: string) => void }) {
  const [text, setText] = useState('')
  const [search, setSearch] = useState<string | null>(null)

  return (
    <>
      <div className="flex items-end gap-2">
        <div className="min-w-0 flex-1">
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
        </div>
        <Button variant="secondary" onClick={() => setSearch(text.trim())}>
          Find pet
        </Button>
      </div>
      {search !== null && <PetResults search={search} onChoose={onChoose} />}
    </>
  )
}

function PetResults({ search, onChoose }: { search: string; onChoose: (petId: string) => void }) {
  const pets = usePetSearch(search)

  if (pets.error) {
    return <ErrorState error={pets.error} onRetry={() => void pets.refetch()} />
  }

  if (!pets.data) {
    return <LoadingState />
  }

  if (pets.data.length === 0) {
    return <EmptyState message="No pets found." />
  }

  return (
    <ul aria-label="Matching pets" className="flex flex-col items-start gap-1 rounded-control border border-line px-3 py-2">
      {pets.data.map((pet) => (
        <li key={pet.id}>
          <button type="button" onClick={() => onChoose(pet.id)} className={`${linkClass} text-left`}>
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
