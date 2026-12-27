import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { ApiError } from '../../shared/api/ApiError'
import { FieldGroup } from '../../shared/ui/FieldGroup'
import { FormCard } from '../../shared/ui/FormCard'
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

  return (
    <FormCard onSubmit={() => save.mutate()} error={save.error} isPending={save.isPending} cancelTo={pet ? `/pets/${pet.id}` : `/owners/${ownerId}`}>
      <FieldGroup title="Animal">
        <TextField
          label="Name"
          value={name}
          onChange={(event) => setName(event.target.value)}
          errors={fieldErrors.name}
        />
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
        <SelectField
          label="Sex"
          value={sex}
          onChange={(event) => setSex(event.target.value)}
          errors={fieldErrors.sex}
        >
          <option value="">Choose…</option>
          {sexOptions.map((option) => (
            <option key={option} value={option}>
              {option}
            </option>
          ))}
        </SelectField>
      </FieldGroup>
      <FieldGroup title="Identification">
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
      </FieldGroup>
    </FormCard>
  )
}
