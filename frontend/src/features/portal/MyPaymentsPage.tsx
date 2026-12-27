import { Link } from 'react-router'
import { formatDateTime } from '../../shared/clinicTime'
import { EmptyState } from '../../shared/ui/EmptyState'
import { ErrorState } from '../../shared/ui/ErrorState'
import { LoadingState } from '../../shared/ui/LoadingState'
import { PageHeader } from '../../shared/ui/PageHeader'
import { linkClass, panelClass } from '../../shared/ui/styles'
import { Table } from '../../shared/ui/Table'
import { useClinicTimeZone } from '../auth/api'
import { formatPrice } from '../catalog/numbers'
import { useOwnPayments, type OwnPayment } from './api'

export function MyPaymentsPage() {
  const payments = useOwnPayments()

  return (
    <>
      <PageHeader title="My payments" description="What you have paid to the clinic, the latest first." />
      {payments.isPending && <LoadingState />}
      {payments.error && <ErrorState error={payments.error} onRetry={() => void payments.refetch()} />}
      {payments.data?.length === 0 && (
        <div className={`mt-4 px-panel ${panelClass}`}>
          <EmptyState message="You have no payments." />
        </div>
      )}
      {payments.data && payments.data.length > 0 && <PaymentTable payments={payments.data} />}
    </>
  )
}

function PaymentTable({ payments }: { payments: OwnPayment[] }) {
  const timeZone = useClinicTimeZone()

  return (
    <div className={`mt-4 ${panelClass}`}>
      <Table
        caption={`Times are in ${timeZone} time.`}
        rows={payments}
        rowKey={(payment) => payment.id}
        columns={[
          { header: 'Date', cell: (payment) => formatDateTime(payment.date, timeZone) },
          { header: 'Amount', numeric: true, cell: (payment) => formatPrice(payment.amount) },
          { header: 'Pet', cell: (payment) => payment.petName },
          {
            header: 'Appointment',
            cell: (payment) => (
              <Link to={`/my/appointments/${payment.appointmentId}`} className={linkClass}>
                Open appointment
              </Link>
            ),
          },
        ]}
      />
    </div>
  )
}
