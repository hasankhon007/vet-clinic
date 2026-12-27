import { Pencil, Plus } from 'lucide-react'
import { Link } from 'react-router'
import { ActiveBadge } from '../../shared/ui/ActiveBadge'
import { EmptyState } from '../../shared/ui/EmptyState'
import { ErrorState } from '../../shared/ui/ErrorState'
import { LoadingState } from '../../shared/ui/LoadingState'
import { PageHeader } from '../../shared/ui/PageHeader'
import { buttonClass, panelClass } from '../../shared/ui/styles'
import { Table, type Column } from '../../shared/ui/Table'
import { useCurrentUser } from '../auth/api'
import { ActivationAction } from './ActivationAction'
import { medicationsKey, setMedicationActive, useMedications, type Medication } from './api'
import { formatPrice } from './numbers'

export function MedicationListPage() {
  const { data: user } = useCurrentUser()
  const medications = useMedications()
  const mayChange = user?.role === 'Administrator'

  const columns: Column<Medication>[] = [
    { header: 'SKU', cell: (medication) => medication.sku },
    { header: 'Name', cell: (medication) => medication.name },
    { header: 'Dosage form', cell: (medication) => medication.dosageForm },
    { header: 'Purchase price', numeric: true, cell: (medication) => formatPrice(medication.purchasePrice) },
    { header: 'Sale price', numeric: true, cell: (medication) => formatPrice(medication.salePrice) },
    { header: 'Status', cell: (medication) => <ActiveBadge isActive={medication.isActive} /> },
  ]
  if (mayChange) {
    columns.push(
      {
        header: 'Edit',
        actions: true,
        cell: (medication) => (
          <Link to={`/medications/${medication.id}/edit`} aria-label={`Edit ${medication.name}`} className={buttonClass('secondary')}>
            <Pencil aria-hidden="true" className="size-4" />
            Edit
          </Link>
        ),
      },
      {
        header: 'Activation',
        actions: true,
        cell: (medication) => (
          <ActivationAction
            name={medication.name}
            isActive={medication.isActive}
            setActive={(active) => setMedicationActive(medication.id, active)}
            queryKey={medicationsKey}
          />
        ),
      },
    )
  }

  return (
    <>
      <PageHeader
        title="Medications"
        actions={
          mayChange && (
            <Link to="/medications/new" className={buttonClass('primary')}>
              <Plus aria-hidden="true" className="size-4" />
              New medication
            </Link>
          )
        }
      />

      {medications.isPending && <LoadingState />}
      {medications.error && <ErrorState error={medications.error} onRetry={() => void medications.refetch()} />}
      {medications.data?.length === 0 && (
        <div className={`mt-4 px-panel ${panelClass}`}>
          <EmptyState message="There are no medications yet." />
        </div>
      )}
      {medications.data && medications.data.length > 0 && (
        <div className={`mt-4 ${panelClass}`}>
          <Table className="compact-table" columns={columns} rows={medications.data} rowKey={(medication) => medication.id} />
        </div>
      )}
    </>
  )
}
