export function ErrorMessage({ message }: { message: string }) {
  return (
    <p role="alert" className="rounded border border-red-300 bg-red-50 px-3 py-2 text-red-800">
      {message}
    </p>
  )
}
