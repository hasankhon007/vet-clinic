// The one way the application talks to the API.
import { ApiError, type FieldErrors } from './ApiError'
import { expireSession, getToken } from './session'

export interface RequestOptions {
  method?: 'GET' | 'POST' | 'PUT' | 'DELETE'
  body?: unknown
  signal?: AbortSignal
}

/** Sends a request and reads the JSON answer. */
export async function apiRequest<T>(path: string, options?: RequestOptions): Promise<T> {
  const response = await apiSend(path, options)
  return response.json()
}

/** Sends a request for which the body of a successful answer is not needed. */
export async function apiSend(path: string, { method = 'GET', body, signal }: RequestOptions = {}): Promise<Response> {
  const token = getToken()
  const headers = new Headers({ Accept: 'application/json, application/problem+json' })
  if (token) {
    headers.set('Authorization', `Bearer ${token}`)
  }
  if (body !== undefined) {
    headers.set('Content-Type', 'application/json')
  }

  let response: Response
  try {
    response = await fetch(path, {
      method,
      headers,
      body: body === undefined ? undefined : JSON.stringify(body),
      signal,
    })
  } catch (error) {
    if (signal?.aborted) {
      throw error
    }
    throw new ApiError(0, 'Could not reach the server. Try again.')
  }

  if (response.ok) {
    return response
  }

  // A 401 for a request that carried a token means that the session is over.
  if (response.status === 401 && token) {
    expireSession(token)
  }

  throw await toApiError(response)
}

async function toApiError(response: Response): Promise<ApiError> {
  const fallback = `The request failed (${response.status}). Try again.`
  if (!response.headers.get('Content-Type')?.includes('application/problem+json')) {
    return new ApiError(response.status, fallback)
  }

  const problem: unknown = await response.json().catch(() => null)
  if (!isObject(problem)) {
    return new ApiError(response.status, fallback)
  }

  const message = [problem.detail, problem.title].find((text) => typeof text === 'string')
  return new ApiError(response.status, message ?? fallback, readFieldErrors(problem.errors))
}

function readFieldErrors(errors: unknown): FieldErrors {
  if (!isObject(errors)) {
    return {}
  }

  const fieldErrors: FieldErrors = {}
  for (const [field, messages] of Object.entries(errors)) {
    if (Array.isArray(messages)) {
      fieldErrors[field] = messages.filter((message) => typeof message === 'string')
    }
  }
  return fieldErrors
}

function isObject(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null
}
