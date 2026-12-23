import type { Role } from '../auth/api'

export const roleNames: Record<Role, string> = {
  Administrator: 'Administrator',
  Veterinarian: 'Veterinarian',
  PetOwner: 'Pet owner',
}
