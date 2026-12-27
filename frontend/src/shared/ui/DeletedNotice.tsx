/** Marks a record that is deleted but can still be read. */
export function DeletedNotice({ message }: { message: string }) {
  return (
    <p role="status" className="mt-4 rounded-control border border-warning/30 bg-warning-soft px-3 py-2 text-warning">
      {message}
    </p>
  )
}
