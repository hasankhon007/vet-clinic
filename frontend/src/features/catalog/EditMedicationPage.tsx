import { useParams } from 'react-router'
import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { LoadingState } from '../../shared/ui/LoadingState'
import { useMedication } from './api'
import { MedicationForm } from './MedicationForm'

export function EditMedicationPage() {
  const { id = '' } = useParams()
  const medication = useMedication(id)

  return (
    <>
      <h1 className="text-2xl font-semibold">Edit medication</h1>
      {medication.data ? (
        <MedicationForm key={medication.data.id} medication={medication.data} />
      ) : medication.error ? (
        <div className="mt-4 flex flex-col items-start gap-2">
          <ErrorMessage message={medication.error.message} />
          <Button onClick={() => void medication.refetch()}>Try again</Button>
        </div>
      ) : (
        <LoadingState />
      )}
    </>
  )
}
