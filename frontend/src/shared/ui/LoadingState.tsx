export function LoadingState() {
  return (
    <p role="status" className="flex items-center gap-2 py-4 text-muted">
      <span aria-hidden="true" className="size-4 animate-spin rounded-full border-2 border-line border-t-accent" />
      Loading…
    </p>
  )
}
