import { useMutation } from '@tanstack/react-query'
import { useState, type SubmitEvent } from 'react'
import { Navigate } from 'react-router'
import { ApiError } from '../../shared/api/ApiError'
import { startSession } from '../../shared/api/session'
import { useSession } from '../../shared/api/useSession'
import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { TextField } from '../../shared/ui/TextField'
import { ApiStatus } from '../health/ApiStatus'
import { signIn } from './api'

export function SignInPage() {
  const { token, expired } = useSession()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const login = useMutation({
    mutationFn: signIn,
    onSuccess: (result) => startSession(result.accessToken),
  })

  if (token) {
    return <Navigate to="/" replace />
  }

  const fieldErrors = login.error instanceof ApiError ? login.error.fieldErrors : {}
  const hasFieldErrors = Object.keys(fieldErrors).length > 0

  function submit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault()
    login.mutate({ email, password })
  }

  return (
    <main className="mx-auto flex max-w-sm flex-col gap-4 px-4 py-16">
      <h1 className="text-2xl font-semibold">Veterinary Clinic</h1>
      <h2 className="text-lg">Sign in</h2>

      {expired && !login.error && (
        <p role="status" className="rounded border border-amber-300 bg-amber-50 px-3 py-2">
          Your session has ended. Sign in again.
        </p>
      )}
      {login.error && !hasFieldErrors && <ErrorMessage message={login.error.message} />}

      {/* noValidate: the server validates, and its messages are shown next to the fields. */}
      <form noValidate onSubmit={submit} className="flex flex-col gap-4">
        <TextField
          label="Email"
          type="email"
          autoComplete="username"
          value={email}
          onChange={(event) => setEmail(event.target.value)}
          errors={fieldErrors.email}
        />
        <TextField
          label="Password"
          type="password"
          autoComplete="current-password"
          value={password}
          onChange={(event) => setPassword(event.target.value)}
          errors={fieldErrors.password}
        />
        <Button type="submit" disabled={login.isPending}>
          {login.isPending ? 'Signing in…' : 'Sign in'}
        </Button>
      </form>

      <ApiStatus />
    </main>
  )
}
