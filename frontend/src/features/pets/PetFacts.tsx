import type { ReactNode } from 'react'
import type { Pet } from './api'

/** The card data of a pet. The children are rows shown before it. */
export function PetFacts({ pet, children }: { pet: Pet; children?: ReactNode }) {
  return (
    <dl className="mt-4 grid max-w-md grid-cols-[auto_1fr] gap-x-4 gap-y-1">
      {children}
      <dt className="text-slate-600">Species</dt>
      <dd>{pet.species}</dd>
      <dt className="text-slate-600">Breed</dt>
      <dd>{pet.breed}</dd>
      <dt className="text-slate-600">Sex</dt>
      <dd>{pet.sex}</dd>
      <dt className="text-slate-600">Date of birth</dt>
      <dd>{pet.dateOfBirth}</dd>
      <dt className="text-slate-600">Coloring</dt>
      <dd>{pet.coloring}</dd>
      <dt className="text-slate-600">Chip number</dt>
      <dd>{pet.chipNumber ?? 'None'}</dd>
    </dl>
  )
}
