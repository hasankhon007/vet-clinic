import type { Role } from '../auth/api'

export interface Page {
  path: string
  title: string
  /** The roles that see the page in their navigation and may open it. */
  roles: readonly Role[]
}

const staff: readonly Role[] = ['Administrator', 'Veterinarian']

export const pages: readonly Page[] = [
  { path: '/appointments', title: 'Appointments', roles: staff },
  { path: '/owners', title: 'Owners', roles: staff },
  { path: '/pets', title: 'Pets', roles: staff },
  { path: '/employees', title: 'Employees', roles: ['Administrator'] },
  { path: '/services', title: 'Services', roles: staff },
  { path: '/medications', title: 'Medications', roles: staff },
  { path: '/my/profile', title: 'My profile', roles: ['PetOwner'] },
  { path: '/my/pets', title: 'My pets', roles: ['PetOwner'] },
  { path: '/my/appointments', title: 'My appointments', roles: ['PetOwner'] },
  { path: '/my/payments', title: 'My payments', roles: ['PetOwner'] },
]
