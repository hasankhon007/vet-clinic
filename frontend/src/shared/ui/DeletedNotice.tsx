/** Marks a record that is deleted but can still be read. */
export function DeletedNotice({ message }: { message: string }) {
  return (
    <p role="status" className="mt-4 rounded border border-amber-300 bg-amber-50 px-3 py-2 text-amber-900">
      {message}
    </p>
  )
}
