import { Navigate } from 'react-router'
import { endSession } from '../../shared/api/session'
import { useSession } from '../../shared/api/useSession'
import { Button } from '../../shared/ui/Button'
import { ErrorState } from '../../shared/ui/ErrorState'
import { LoadingState } from '../../shared/ui/LoadingState'
import { AppLayout } from '../layout/AppLayout'
import { useCurrentUser } from './api'

/** Shows the application to a signed-in user and the sign-in page to anyone else. */
export function RequireSession() {
  const { token } = useSession()
  const currentUser = useCurrentUser(token !== null)

  if (!token) {
    return <Navigate to="/sign-in" replace />
  }

  if (currentUser.data) {
    return <AppLayout user={currentUser.data} />
  }

  if (currentUser.error) {
    return (
      <main className="mx-auto flex max-w-sm flex-col items-start gap-3 px-4 py-16">
        <ErrorState error={currentUser.error} onRetry={() => void currentUser.refetch()} />
        <Button variant="secondary" onClick={endSession}>
          Sign out
        </Button>
      </main>
    )
  }

  return <LoadingState />
}
