export function ErrorMessage({ message }: { message: string }) {
  return (
    <p role="alert" className="rounded-control border border-danger/40 bg-danger-soft px-3 py-2 text-danger-strong">
      {message}
    </p>
  )
}
