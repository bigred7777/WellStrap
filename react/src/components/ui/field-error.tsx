import { errorField, errorText } from '@/lib/api/errors'
import { ErrorMessage } from './error-message'

/** Shows a server refusal beside the field it is about. Renders nothing for other fields or without an error. */
export function FieldError({ error, field }: { error: unknown; field: string }) {
  if (!error || errorField(error) !== field) {
    return null
  }

  return (
    <p role="alert" className="mt-1 text-sm text-red-700">
      {errorText(error)}
    </p>
  )
}

/** Shows a server refusal that is not about any one of the given fields. */
export function FormError({ error, fields }: { error: unknown; fields: string[] }) {
  const field = errorField(error)
  if (field && fields.includes(field)) {
    return null
  }

  return <ErrorMessage error={error} />
}
