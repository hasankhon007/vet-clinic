import type { ReactNode } from 'react'
import { NotFoundPage } from '../layout/NotFoundPage'
import { useCurrentUser, type Role } from './api'

/** Keeps a page from roles that cannot use it. The API enforces the permission itself. */
export function RequireRole({ roles, children }: { roles: readonly Role[]; children: ReactNode }) {
  const { data: user } = useCurrentUser()

  return user && roles.includes(user.role) ? children : <NotFoundPage />
}
