import { PageHeader } from '../../shared/ui/PageHeader'
import { ServiceForm } from './ServiceForm'

export function NewServicePage() {
  return (
    <>
      <PageHeader title="New service" />
      <ServiceForm />
    </>
  )
}
