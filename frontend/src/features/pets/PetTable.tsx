import { Link } from 'react-router'
import { linkClass } from '../../shared/ui/styles'
import { Table, type Column } from '../../shared/ui/Table'
import type { Pet } from './api'

interface PetTableProps {
  pets: Pet[]
  showOwner?: boolean
  /** The ID of the heading that names the table. */
  labelledBy?: string
}

export function PetTable({ pets, showOwner = false, labelledBy }: PetTableProps) {
  const columns: Column<Pet>[] = [
    {
      header: 'Name',
      cell: (pet) => (
        <Link to={`/pets/${pet.id}`} className={linkClass}>
          {pet.name}
        </Link>
      ),
    },
    { header: 'Species', cell: (pet) => pet.species },
    { header: 'Breed', cell: (pet) => pet.breed },
    { header: 'Chip number', cell: (pet) => pet.chipNumber },
  ]
  if (showOwner) {
    columns.push({
      header: 'Owner',
      cell: (pet) => (
        <Link to={`/owners/${pet.ownerId}`} className={linkClass}>
          {pet.ownerName}
        </Link>
      ),
    })
  }

  return <Table labelledBy={labelledBy} columns={columns} rows={pets} rowKey={(pet) => pet.id} />
}
