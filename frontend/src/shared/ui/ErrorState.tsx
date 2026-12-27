import { Lock } from 'lucide-react'
import { ApiError } from '../api/ApiError'
import { Button } from './Button'
import { ErrorMessage } from './ErrorMessage'

/** What could not be loaded, with a way to try again. A refusal for the role is shown as such. */
export function ErrorState({ error, onRetry }: { error: Error; onRetry: () => void }) {
  const noAccess = error instanceof ApiError && error.status === 403

  return (
    <div className="mt-4 flex flex-col items-start gap-3">
      {noAccess && (
        <h2 className="flex items-center gap-2 text-section font-semibold">
          <Lock aria-hidden="true" className="size-5 text-muted" />
          No access
        </h2>
      )}
      <ErrorMessage message={error.message} />
      <Button variant="secondary" onClick={onRetry}>
        Try again
      </Button>
    </div>
  )
}
