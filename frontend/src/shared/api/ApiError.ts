export type FieldErrors = Record<string, string[]>

/** A request that did not succeed. The status is 0 when the server was not reached. */
export class ApiError extends Error {
  readonly status: number
  /** Validation messages by field name, from a 400 problem details response. */
  readonly fieldErrors: FieldErrors

  constructor(status: number, message: string, fieldErrors: FieldErrors = {}) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.fieldErrors = fieldErrors
  }
}
