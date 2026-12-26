import { useParams } from 'react-router'
import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { LoadingState } from '../../shared/ui/LoadingState'
import { useService } from './api'
import { ServiceForm } from './ServiceForm'

export function EditServicePage() {
  const { id = '' } = useParams()
  const service = useService(id)

  return (
    <>
      <h1 className="text-2xl font-semibold">Edit service</h1>
      {service.data ? (
        <ServiceForm key={service.data.id} service={service.data} />
      ) : service.error ? (
        <div className="mt-4 flex flex-col items-start gap-2">
          <ErrorMessage message={service.error.message} />
          <Button onClick={() => void service.refetch()}>Try again</Button>
        </div>
      ) : (
        <LoadingState />
      )}
    </>
  )
}
