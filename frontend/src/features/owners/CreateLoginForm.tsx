import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState, type SubmitEvent } from 'react'
import { ApiError } from '../../shared/api/ApiError'
import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { panelClass } from '../../shared/ui/styles'
import { TextField } from '../../shared/ui/TextField'
import { createOwnerLogin, ownersKey } from './api'

/** Gives an owner without a login an account, with a password set by the administrator. */
export function CreateLoginForm({ ownerId }: { ownerId: string }) {
  const queryClient = useQueryClient()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')

  const create = useMutation({
    mutationFn: () => createOwnerLogin(ownerId, { email, password }),
    // Also after a failure: a 409 can mean that the owner got a login in the meantime.
    onSettled: () => queryClient.invalidateQueries({ queryKey: ownersKey }),
  })

  const fieldErrors = create.error instanceof ApiError ? create.error.fieldErrors : {}
  const hasFieldErrors = Object.keys(fieldErrors).length > 0

  function submit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault()
    create.mutate()
  }

  return (
    <form noValidate onSubmit={submit} aria-label="Create login" className={`flex flex-col gap-4 p-panel ${panelClass}`}>
      <h2 className="text-section font-semibold">Create login</h2>
      {create.error && !hasFieldErrors && <ErrorMessage message={create.error.message} />}

      <TextField
        label="Login email"
        type="email"
        autoComplete="off"
        value={email}
        onChange={(event) => setEmail(event.target.value)}
        errors={fieldErrors.email}
      />
      <TextField
        label="Initial password"
        type="password"
        autoComplete="new-password"
        value={password}
        onChange={(event) => setPassword(event.target.value)}
        errors={fieldErrors.password}
      />

      <Button type="submit" disabled={create.isPending}>
        {create.isPending ? 'Creating…' : 'Create login'}
      </Button>
    </form>
  )
}
