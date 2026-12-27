import { Link } from 'react-router'
import { formatDateTime } from '../../shared/clinicTime'
import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { LoadingState } from '../../shared/ui/LoadingState'
import { useClinicTimeZone } from '../auth/api'
import { formatPrice } from '../catalog/numbers'
import { useOwnPayments, type OwnPayment } from './api'

export function MyPaymentsPage() {
  const payments = useOwnPayments()

  return (
    <>
      <h1 className="text-2xl font-semibold">My payments</h1>
      {payments.isPending && <LoadingState />}
      {payments.error && (
        <div className="mt-4 flex flex-col items-start gap-2">
          <ErrorMessage message={payments.error.message} />
          <Button onClick={() => void payments.refetch()}>Try again</Button>
        </div>
      )}
      {payments.data?.length === 0 && <p className="mt-4 text-slate-600">You have no payments.</p>}
      {payments.data && payments.data.length > 0 && <PaymentTable payments={payments.data} />}
    </>
  )
}

function PaymentTable({ payments }: { payments: OwnPayment[] }) {
  const timeZone = useClinicTimeZone()

  return (
    <div className="mt-4 overflow-x-auto">
      <table className="w-full text-left">
        <caption className="text-left text-sm text-slate-600">Times are in {timeZone} time.</caption>
        <thead>
          <tr className="border-b border-slate-300">
            <th scope="col" className="py-2 pr-4">Date</th>
            <th scope="col" className="py-2 pr-4">Amount</th>
            <th scope="col" className="py-2 pr-4">Pet</th>
            <th scope="col" className="py-2">Appointment</th>
          </tr>
        </thead>
        <tbody>
          {payments.map((payment) => (
            <tr key={payment.id} className="border-b border-slate-200">
              <td className="py-2 pr-4">{formatDateTime(payment.date, timeZone)}</td>
              <td className="py-2 pr-4">{formatPrice(payment.amount)}</td>
              <td className="py-2 pr-4">{payment.petName}</td>
              <td className="py-2">
                <Link to={`/my/appointments/${payment.appointmentId}`} className="text-teal-700 underline">
                  Open appointment
                </Link>
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}
