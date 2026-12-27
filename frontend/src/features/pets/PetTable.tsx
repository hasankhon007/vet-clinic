import { Link } from 'react-router'
import type { Pet } from './api'

interface PetTableProps {
  pets: Pet[]
  showOwner?: boolean
  /** Where the pages of the single pets are. */
  basePath?: string
}

export function PetTable({ pets, showOwner = false, basePath = '/pets' }: PetTableProps) {
  return (
    <div className="mt-4 overflow-x-auto">
      <table className="w-full text-left">
        <thead>
          <tr className="border-b border-slate-300">
            <th scope="col" className="py-2 pr-4">Name</th>
            <th scope="col" className="py-2 pr-4">Species</th>
            <th scope="col" className="py-2 pr-4">Breed</th>
            <th scope="col" className="py-2 pr-4">Chip number</th>
            {showOwner && <th scope="col" className="py-2">Owner</th>}
          </tr>
        </thead>
        <tbody>
          {pets.map((pet) => (
            <tr key={pet.id} className="border-b border-slate-200">
              <td className="py-2 pr-4">
                <Link to={`${basePath}/${pet.id}`} className="text-teal-700 underline">
                  {pet.name}
                </Link>
              </td>
              <td className="py-2 pr-4">{pet.species}</td>
              <td className="py-2 pr-4">{pet.breed}</td>
              <td className="py-2 pr-4">{pet.chipNumber}</td>
              {showOwner && (
                <td className="py-2">
                  <Link to={`/owners/${pet.ownerId}`} className="text-teal-700 underline">
                    {pet.ownerName}
                  </Link>
                </td>
              )}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}
