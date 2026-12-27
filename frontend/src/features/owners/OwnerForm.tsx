import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { ApiError } from '../../shared/api/ApiError'
import { FieldGroup } from '../../shared/ui/FieldGroup'
import { FormCard } from '../../shared/ui/FormCard'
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

  return (
    <FormCard onSubmit={() => save.mutate()} error={save.error} isPending={save.isPending} cancelTo={owner ? `/owners/${owner.id}` : '/owners'}>
      <FieldGroup title="Contact details">
        <div className="sm:col-span-2">
        <TextField
          label="Full name"
          value={fullName}
          onChange={(event) => setFullName(event.target.value)}
          errors={fieldErrors.fullName}
        />
        </div>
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
      </FieldGroup>
    </FormCard>
  )
}
