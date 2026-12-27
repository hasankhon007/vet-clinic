import { useParams } from 'react-router'
import { ErrorState } from '../../shared/ui/ErrorState'
import { LoadingState } from '../../shared/ui/LoadingState'
import { PageHeader } from '../../shared/ui/PageHeader'
import { useService } from './api'
import { ServiceForm } from './ServiceForm'

export function EditServicePage() {
  const { id = '' } = useParams()
  const service = useService(id)

  return (
    <>
      <PageHeader title="Edit service" />
      {service.data ? (
        <ServiceForm key={service.data.id} service={service.data} />
      ) : service.error ? (
        <ErrorState error={service.error} onRetry={() => void service.refetch()} />
      ) : (
        <LoadingState />
      )}
    </>
  )
}
