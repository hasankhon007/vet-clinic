// The access token of the signed-in user. It is kept for the browser tab only,
// so that closing the tab on a shared computer ends the session.

const STORAGE_KEY = 'vetclinic.accessToken'

let expired = false
const listeners = new Set<() => void>()

export function getToken(): string | null {
  return sessionStorage.getItem(STORAGE_KEY)
}

/** True when the API refused the token, as opposed to the user signing out. */
export function hasSessionExpired(): boolean {
  return expired
}

export function startSession(token: string): void {
  expired = false
  sessionStorage.setItem(STORAGE_KEY, token)
  notify()
}

export function endSession(): void {
  expired = false
  sessionStorage.removeItem(STORAGE_KEY)
  notify()
}

/** Ends the session only if the refused token is still the current one. */
export function expireSession(refusedToken: string): void {
  if (getToken() !== refusedToken) {
    return
  }
  expired = true
  sessionStorage.removeItem(STORAGE_KEY)
  notify()
}

export function subscribeToSession(listener: () => void): () => void {
  listeners.add(listener)
  return () => {
    listeners.delete(listener)
  }
}

function notify(): void {
  listeners.forEach((listener) => listener())
}
