/** An error the user needs to read, announced to screen readers. Renders nothing without an error. */
export function ErrorMessage({ error }: { error: unknown }) {
  if (!error) {
    return null
  }

  const message = error instanceof Error ? error.message : 'Something went wrong.'

  return (
    <p role="alert" className="rounded-md border border-red-200 bg-red-50 px-3 py-2 text-sm text-red-800">
      {message}
    </p>
  )
}
