import { PageHeader } from '../../shared/ui/PageHeader'
import { MedicationForm } from './MedicationForm'

export function NewMedicationPage() {
  return (
    <>
      <PageHeader title="New medication" />
      <MedicationForm />
    </>
  )
}
