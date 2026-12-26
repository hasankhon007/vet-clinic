import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState, type SubmitEvent } from 'react'
import { Link, useNavigate } from 'react-router'
import { ApiError } from '../../shared/api/ApiError'
import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { SelectField } from '../../shared/ui/SelectField'
import { TextField } from '../../shared/ui/TextField'
import { categoryOptions, createService, servicesKey, updateService, type Service } from './api'
import { formatPrice, readNumber, readWholeNumber } from './numbers'

/** Creates a service, or edits the given one. The active flag is changed in the list. */
export function ServiceForm({ service }: { service?: Service }) {
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const [code, setCode] = useState(service?.code ?? '')
  const [name, setName] = useState(service?.name ?? '')
  const [category, setCategory] = useState<string>(service?.category ?? '')
  const [durationMinutes, setDurationMinutes] = useState(service ? String(service.durationMinutes) : '')
  const [price, setPrice] = useState(service ? formatPrice(service.price) : '')

  const save = useMutation({
    mutationFn: () => {
      const fields = {
        code,
        name,
        category,
        durationMinutes: readWholeNumber(durationMinutes),
        price: readNumber(price),
      }
      return service ? updateService(service.id, fields) : createService(fields)
    },
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: servicesKey })
      await navigate('/services')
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

      <TextField
        label="Code"
        value={code}
        onChange={(event) => setCode(event.target.value)}
        errors={fieldErrors.code}
      />
      <TextField
        label="Name"
        value={name}
        onChange={(event) => setName(event.target.value)}
        errors={fieldErrors.name}
      />
      <SelectField
        label="Category"
        value={category}
        onChange={(event) => setCategory(event.target.value)}
        errors={fieldErrors.category}
      >
        <option value="">Choose…</option>
        {categoryOptions.map((option) => (
          <option key={option} value={option}>
            {option}
          </option>
        ))}
      </SelectField>
      <TextField
        label="Duration in minutes"
        inputMode="numeric"
        value={durationMinutes}
        onChange={(event) => setDurationMinutes(event.target.value)}
        errors={fieldErrors.durationMinutes}
      />
      <TextField
        label="Price"
        inputMode="decimal"
        value={price}
        onChange={(event) => setPrice(event.target.value)}
        errors={fieldErrors.price}
      />

      <div className="flex items-center gap-4">
        <Button type="submit" disabled={save.isPending}>
          {save.isPending ? 'Saving…' : 'Save'}
        </Button>
        <Link to="/services" className="text-teal-700 underline">
          Cancel
        </Link>
      </div>
    </form>
  )
}
