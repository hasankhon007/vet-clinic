import { Link } from 'react-router'
import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { LoadingState } from '../../shared/ui/LoadingState'
import { useCurrentUser } from '../auth/api'
import { ActivationAction } from './ActivationAction'
import { servicesKey, setServiceActive, useServices } from './api'
import { formatPrice } from './numbers'

export function ServiceListPage() {
  const { data: user } = useCurrentUser()
  const services = useServices()
  const mayChange = user?.role === 'Administrator'

  return (
    <>
      <div className="flex flex-wrap items-center justify-between gap-4">
        <h1 className="text-2xl font-semibold">Services</h1>
        {mayChange && (
          <Link to="/services/new" className="text-teal-700 underline">
            New service
          </Link>
        )}
      </div>

      {services.isPending && <LoadingState />}
      {services.error && (
        <div className="mt-4 flex flex-col items-start gap-2">
          <ErrorMessage message={services.error.message} />
          <Button onClick={() => void services.refetch()}>Try again</Button>
        </div>
      )}
      {services.data?.length === 0 && <p className="mt-4 text-slate-600">There are no services yet.</p>}
      {services.data && services.data.length > 0 && (
        <div className="mt-4 overflow-x-auto">
          <table className="w-full text-left">
            <thead>
              <tr className="border-b border-slate-300">
                <th scope="col" className="py-2 pr-4">Code</th>
                <th scope="col" className="py-2 pr-4">Name</th>
                <th scope="col" className="py-2 pr-4">Category</th>
                <th scope="col" className="py-2 pr-4 text-right">Duration</th>
                <th scope="col" className="py-2 pr-4 text-right">Price</th>
                <th scope="col" className="py-2 pr-4">Status</th>
                {mayChange && (
                  <th scope="col" className="py-2">
                    <span className="sr-only">Actions</span>
                  </th>
                )}
              </tr>
            </thead>
            <tbody>
              {services.data.map((service) => (
                <tr key={service.id} className="border-b border-slate-200">
                  <td className="py-2 pr-4">{service.code}</td>
                  <td className="py-2 pr-4">{service.name}</td>
                  <td className="py-2 pr-4">{service.category}</td>
                  <td className="py-2 pr-4 text-right">{service.durationMinutes} min</td>
                  <td className="py-2 pr-4 text-right">{formatPrice(service.price)}</td>
                  <td className="py-2 pr-4">{service.isActive ? 'Active' : 'Deactivated'}</td>
                  {mayChange && (
                    <td className="py-2">
                      <div className="flex flex-wrap gap-x-4">
                        <Link
                          to={`/services/${service.id}/edit`}
                          aria-label={`Edit ${service.name}`}
                          className="text-teal-700 underline"
                        >
                          Edit
                        </Link>
                        <ActivationAction
                          name={service.name}
                          isActive={service.isActive}
                          setActive={(active) => setServiceActive(service.id, active)}
                          queryKey={servicesKey}
                        />
                      </div>
                    </td>
                  )}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </>
  )
}
