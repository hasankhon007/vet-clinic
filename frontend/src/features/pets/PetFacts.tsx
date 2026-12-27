import type { ReactNode } from 'react'
import { formatAge } from '../../shared/clinicTime'
import { Fact, Facts } from '../../shared/ui/Facts'
import { panelClass } from '../../shared/ui/styles'
import { useClinicTimeZone } from '../auth/api'
import type { Pet } from './api'

/** The card data of a pet. The children are facts shown after the age. */
export function PetFacts({ pet, children }: { pet: Pet; children?: ReactNode }) {
  const timeZone = useClinicTimeZone()

  return (
    <div className={`mt-4 p-panel ${panelClass}`}>
      <Facts className="grid-cols-2 md:grid-cols-4">
        <Fact label="Species">{pet.species}</Fact>
        <Fact label="Breed">{pet.breed}</Fact>
        <Fact label="Age">{formatAge(pet.dateOfBirth, timeZone)}</Fact>
        {children}
        <Fact label="Sex">{pet.sex}</Fact>
        <Fact label="Date of birth">{pet.dateOfBirth}</Fact>
        <Fact label="Coloring">{pet.coloring}</Fact>
        <Fact label="Chip number" className="col-span-2 md:col-span-1">{pet.chipNumber ?? 'None'}</Fact>
      </Facts>
    </div>
  )
}
