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
import { servicesKey, setServiceActive, useServices, type Service } from './api'
import { formatPrice } from './numbers'

export function ServiceListPage() {
  const { data: user } = useCurrentUser()
  const services = useServices()
  const mayChange = user?.role === 'Administrator'

  const columns: Column<Service>[] = [
    { header: 'Code', cell: (service) => service.code },
    { header: 'Name', cell: (service) => service.name },
    { header: 'Category', cell: (service) => service.category },
    { header: 'Duration', numeric: true, cell: (service) => `${service.durationMinutes} min` },
    { header: 'Price', numeric: true, cell: (service) => formatPrice(service.price) },
    { header: 'Status', cell: (service) => <ActiveBadge isActive={service.isActive} /> },
  ]
  if (mayChange) {
    columns.push(
      {
        header: 'Edit',
        actions: true,
        cell: (service) => (
          <Link to={`/services/${service.id}/edit`} aria-label={`Edit ${service.name}`} className={buttonClass('secondary')}>
            <Pencil aria-hidden="true" className="size-4" />
            Edit
          </Link>
        ),
      },
      {
        header: 'Activation',
        actions: true,
        cell: (service) => (
          <ActivationAction
            name={service.name}
            isActive={service.isActive}
            setActive={(active) => setServiceActive(service.id, active)}
            queryKey={servicesKey}
          />
        ),
      },
    )
  }

  return (
    <>
      <PageHeader
        title="Services"
        actions={
          mayChange && (
            <Link to="/services/new" className={buttonClass('primary')}>
              <Plus aria-hidden="true" className="size-4" />
              New service
            </Link>
          )
        }
      />

      {services.isPending && <LoadingState />}
      {services.error && <ErrorState error={services.error} onRetry={() => void services.refetch()} />}
      {services.data?.length === 0 && (
        <div className={`mt-4 px-panel ${panelClass}`}>
          <EmptyState message="There are no services yet." />
        </div>
      )}
      {services.data && services.data.length > 0 && (
        <div className={`mt-4 ${panelClass}`}>
          <Table className="compact-table" columns={columns} rows={services.data} rowKey={(service) => service.id} />
        </div>
      )}
    </>
  )
}
