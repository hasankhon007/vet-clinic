import { Link } from 'react-router'
import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { LoadingState } from '../../shared/ui/LoadingState'
import { useCurrentUser } from '../auth/api'
import { ActivationAction } from './ActivationAction'
import { medicationsKey, setMedicationActive, useMedications } from './api'
import { formatPrice } from './numbers'

export function MedicationListPage() {
  const { data: user } = useCurrentUser()
  const medications = useMedications()
  const mayChange = user?.role === 'Administrator'

  return (
    <>
      <div className="flex flex-wrap items-center justify-between gap-4">
        <h1 className="text-2xl font-semibold">Medications</h1>
        {mayChange && (
          <Link to="/medications/new" className="text-teal-700 underline">
            New medication
          </Link>
        )}
      </div>

      {medications.isPending && <LoadingState />}
      {medications.error && (
        <div className="mt-4 flex flex-col items-start gap-2">
          <ErrorMessage message={medications.error.message} />
          <Button onClick={() => void medications.refetch()}>Try again</Button>
        </div>
      )}
      {medications.data?.length === 0 && <p className="mt-4 text-slate-600">There are no medications yet.</p>}
      {medications.data && medications.data.length > 0 && (
        <div className="mt-4 overflow-x-auto">
          <table className="w-full text-left">
            <thead>
              <tr className="border-b border-slate-300">
                <th scope="col" className="py-2 pr-4">SKU</th>
                <th scope="col" className="py-2 pr-4">Name</th>
                <th scope="col" className="py-2 pr-4">Dosage form</th>
                <th scope="col" className="py-2 pr-4 text-right">Purchase price</th>
                <th scope="col" className="py-2 pr-4 text-right">Sale price</th>
                <th scope="col" className="py-2 pr-4">Status</th>
                {mayChange && (
                  <th scope="col" className="py-2">
                    <span className="sr-only">Actions</span>
                  </th>
                )}
              </tr>
            </thead>
            <tbody>
              {medications.data.map((medication) => (
                <tr key={medication.id} className="border-b border-slate-200">
                  <td className="py-2 pr-4">{medication.sku}</td>
                  <td className="py-2 pr-4">{medication.name}</td>
                  <td className="py-2 pr-4">{medication.dosageForm}</td>
                  <td className="py-2 pr-4 text-right">{formatPrice(medication.purchasePrice)}</td>
                  <td className="py-2 pr-4 text-right">{formatPrice(medication.salePrice)}</td>
                  <td className="py-2 pr-4">{medication.isActive ? 'Active' : 'Deactivated'}</td>
                  {mayChange && (
                    <td className="py-2">
                      <div className="flex flex-wrap gap-x-4">
                        <Link
                          to={`/medications/${medication.id}/edit`}
                          aria-label={`Edit ${medication.name}`}
                          className="text-teal-700 underline"
                        >
                          Edit
                        </Link>
                        <ActivationAction
                          name={medication.name}
                          isActive={medication.isActive}
                          setActive={(active) => setMedicationActive(medication.id, active)}
                          queryKey={medicationsKey}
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
