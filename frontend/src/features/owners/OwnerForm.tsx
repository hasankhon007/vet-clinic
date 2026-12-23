import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState, type SubmitEvent } from 'react'
import { Link, useNavigate } from 'react-router'
import { ApiError } from '../../shared/api/ApiError'
import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { TextField } from '../../shared/ui/TextField'
import { createOwner, ownersKey, updateOwner, type Owner } from './api'

/** Creates an owner, or edits the given one. */
export function OwnerForm({ owner }: { owner?: Owner }) {
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const [fullName, setFullName] = useState(owner?.fullName ?? '')
  const [phone, setPhone] = useState(owner?.phone ?? '')
  const [email, setEmail] = useState(owner?.email ?? '')

  const save = useMutation({
    mutationFn: () => {
      const fields = { fullName, phone, email: email || null }
      return owner ? updateOwner(owner.id, fields) : createOwner(fields)
    },
    onSuccess: async (saved) => {
      await queryClient.invalidateQueries({ queryKey: ownersKey })
      await navigate(`/owners/${saved.id}`)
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
        label="Full name"
        value={fullName}
        onChange={(event) => setFullName(event.target.value)}
        errors={fieldErrors.fullName}
      />
      <TextField
        label="Phone (with + and country code)"
        type="tel"
        value={phone}
        onChange={(event) => setPhone(event.target.value)}
        errors={fieldErrors.phone}
      />
      <TextField
        label="Email (optional)"
        type="email"
        autoComplete="off"
        value={email}
        onChange={(event) => setEmail(event.target.value)}
        errors={fieldErrors.email}
      />

      <div className="flex items-center gap-4">
        <Button type="submit" disabled={save.isPending}>
          {save.isPending ? 'Saving…' : 'Save'}
        </Button>
        <Link to={owner ? `/owners/${owner.id}` : '/owners'} className="text-teal-700 underline">
          Cancel
        </Link>
      </div>
    </form>
  )
}
