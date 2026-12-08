/** An error response from the API, carrying the server's own code and message where it sent them. */
export class ApiError extends Error {
  readonly status: number
  readonly code?: string

  constructor(status: number, message: string, code?: string) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.code = code
  }
}

/** The shape of ABP's error responses. */
interface AbpErrorBody {
  error?: {
    code?: string
    message?: string
    details?: string
    validationErrors?: { message: string; members?: string[] }[]
  }
}

export interface ApiRequest extends Omit<RequestInit, 'body'> {
  /** Sent as JSON. */
  body?: unknown
}

let accessTokenSource: () => string | undefined = () => undefined

/** The session tells the API client where to find the current access token. */
export function setAccessTokenSource(source: () => string | undefined) {
  accessTokenSource = source
}

/**
 * The server's anti-forgery token, which it hands out in a cookie with the application
 * configuration. The sign-in pages share this site, so a signed-in browser sends the sign-in
 * cookie with every call, and the server then refuses anything that changes data unless this
 * token comes back in a header.
 */
function antiForgeryToken(): string | undefined {
  const entry = document.cookie.split('; ').find((part) => part.startsWith('XSRF-TOKEN='))
  return entry ? decodeURIComponent(entry.slice('XSRF-TOKEN='.length)) : undefined
}

const readOnlyMethods = ['GET', 'HEAD', 'OPTIONS']

/**
 * Calls the API on this site and returns the JSON response. The API is always
 * on the same origin as the app, so `path` starts with "/api/".
 */
export async function apiFetch<T = void>(path: string, request: ApiRequest = {}): Promise<T> {
  const { body, headers, ...rest } = request
  const token = accessTokenSource()
  const changesData = !readOnlyMethods.includes((rest.method ?? 'GET').toUpperCase())
  const antiForgery = changesData ? antiForgeryToken() : undefined

  const response = await fetch(new URL(path, window.location.origin), {
    ...rest,
    headers: {
      Accept: 'application/json',
      // Marks the call as coming from script, so ABP answers errors as JSON rather than a redirect.
      'X-Requested-With': 'XMLHttpRequest',
      ...(body !== undefined ? { 'Content-Type': 'application/json' } : {}),
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
      ...(antiForgery ? { RequestVerificationToken: antiForgery } : {}),
      ...headers,
    },
    body: body !== undefined ? JSON.stringify(body) : undefined,
  })

  if (!response.ok) {
    throw await toApiError(response)
  }

  const text = await response.text()
  return (text ? JSON.parse(text) : undefined) as T
}

async function toApiError(response: Response): Promise<ApiError> {
  const fallback = `The request failed (${response.status}).`

  let parsed: AbpErrorBody | undefined
  try {
    parsed = (await response.json()) as AbpErrorBody
  } catch {
    // Not JSON (a proxy's error page, for example). Its text is not shown to the user.
    return new ApiError(response.status, fallback)
  }

  const error = parsed?.error
  if (!error) {
    return new ApiError(response.status, fallback)
  }

  const validation = error.validationErrors?.map((v) => v.message).filter(Boolean) ?? []
  const message = validation.length > 0 ? validation.join(' ') : error.message || fallback

  return new ApiError(response.status, message, error.code)
}
