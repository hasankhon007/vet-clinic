import { Inbox } from 'lucide-react'

export function EmptyState({ message }: { message: string }) {
  return (
    <p className="flex items-center gap-3 py-4 text-muted">
      <Inbox aria-hidden="true" className="size-5 shrink-0" />
      <span className="min-w-0 break-words">{message}</span>
    </p>
  )
}
