import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState, type SubmitEvent } from 'react'
import { Link, useNavigate } from 'react-router'
import { ApiError } from '../../shared/api/ApiError'
import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { SelectField } from '../../shared/ui/SelectField'
import { TextField } from '../../shared/ui/TextField'
import { createPet, petsKey, sexOptions, speciesOptions, updatePet, type Pet } from './api'

/** Creates a pet of the owner, or edits the given one. The owner cannot be changed. */
export function PetForm({ ownerId, pet }: { ownerId: string; pet?: Pet }) {
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const [name, setName] = useState(pet?.name ?? '')
  const [species, setSpecies] = useState<string>(pet?.species ?? '')
  const [breed, setBreed] = useState(pet?.breed ?? '')
  const [sex, setSex] = useState<string>(pet?.sex ?? '')
  const [dateOfBirth, setDateOfBirth] = useState(pet?.dateOfBirth ?? '')
  const [coloring, setColoring] = useState(pet?.coloring ?? '')
  const [chipNumber, setChipNumber] = useState(pet?.chipNumber ?? '')

  const save = useMutation({
    mutationFn: () => {
      const fields = { name, species, breed, sex, dateOfBirth, coloring, chipNumber: chipNumber || null }
      return pet ? updatePet(pet.id, fields) : createPet(ownerId, fields)
    },
    onSuccess: async (saved) => {
      await queryClient.invalidateQueries({ queryKey: petsKey })
      await navigate(`/pets/${saved.id}`)
    },
  })

  const fieldErrors = save.error instanceof ApiError ? save.error.fieldErrors : {}
  const hasFieldErrors = Object.keys(fieldErrors).length > 0

  function submit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault()
    save.mutate()
  }

  return (
    // noValidate: the server validates, and its messages are shown next to the fields.
    <form noValidate onSubmit={submit} className="mt-4 flex max-w-md flex-col gap-4">
      {save.error && !hasFieldErrors && <ErrorMessage message={save.error.message} />}

      <TextField label="Name" value={name} onChange={(event) => setName(event.target.value)} errors={fieldErrors.name} />
      <SelectField
        label="Species"
        value={species}
        onChange={(event) => setSpecies(event.target.value)}
        errors={fieldErrors.species}
      >
        <option value="">Choose…</option>
        {speciesOptions.map((option) => (
          <option key={option} value={option}>
            {option}
          </option>
        ))}
      </SelectField>
      <TextField
        label="Breed"
        value={breed}
        onChange={(event) => setBreed(event.target.value)}
        errors={fieldErrors.breed}
      />
      <SelectField label="Sex" value={sex} onChange={(event) => setSex(event.target.value)} errors={fieldErrors.sex}>
        <option value="">Choose…</option>
        {sexOptions.map((option) => (
          <option key={option} value={option}>
            {option}
          </option>
        ))}
      </SelectField>
      <TextField
        label="Date of birth"
        type="date"
        value={dateOfBirth}
        onChange={(event) => setDateOfBirth(event.target.value)}
        errors={fieldErrors.dateOfBirth}
      />
      <TextField
        label="Coloring"
        value={coloring}
        onChange={(event) => setColoring(event.target.value)}
        errors={fieldErrors.coloring}
      />
      <TextField
        label="Chip number (optional)"
        value={chipNumber}
        onChange={(event) => setChipNumber(event.target.value)}
        errors={fieldErrors.chipNumber}
      />

      <div className="flex items-center gap-4">
        <Button type="submit" disabled={save.isPending}>
          {save.isPending ? 'Saving…' : 'Save'}
        </Button>
        <Link to={pet ? `/pets/${pet.id}` : `/owners/${ownerId}`} className="text-teal-700 underline">
          Cancel
        </Link>
      </div>
    </form>
  )
}
