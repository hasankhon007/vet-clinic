import { useParams } from 'react-router'
import { ErrorState } from '../../shared/ui/ErrorState'
import { LoadingState } from '../../shared/ui/LoadingState'
import { PageHeader } from '../../shared/ui/PageHeader'
import { useMedication } from './api'
import { MedicationForm } from './MedicationForm'

export function EditMedicationPage() {
  const { id = '' } = useParams()
  const medication = useMedication(id)

  return (
    <>
      <PageHeader title="Edit medication" />
      {medication.data ? (
        <MedicationForm key={medication.data.id} medication={medication.data} />
      ) : medication.error ? (
        <ErrorState error={medication.error} onRetry={() => void medication.refetch()} />
      ) : (
        <LoadingState />
      )}
    </>
  )
}
