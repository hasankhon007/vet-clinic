import { useMutation } from '@tanstack/react-query'
import { PawPrint } from 'lucide-react'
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
    <main className="flex min-h-screen flex-col items-center justify-center gap-section px-4 py-page">
      <div className="flex w-full max-w-sm flex-col gap-4 rounded-panel border border-line bg-surface p-6">
        <div className="flex flex-col items-center gap-2 text-center">
          <PawPrint aria-hidden="true" className="size-8 text-accent" />
          <h1 className="text-title font-semibold">Veterinary Clinic</h1>
          <h2 className="text-muted">Sign in</h2>
        </div>

      {expired && !login.error && (
        <p role="status" className="rounded-control border border-warning/30 bg-warning-soft px-3 py-2 text-warning">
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

      </div>
      <ApiStatus />
    </main>
  )
}
