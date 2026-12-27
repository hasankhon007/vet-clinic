import { useState, type SubmitEvent } from 'react'
import { ApiError } from '../../shared/api/ApiError'
import { formatDateTime } from '../../shared/clinicTime'
import { Button } from '../../shared/ui/Button'
import { ConfirmDialog } from '../../shared/ui/ConfirmDialog'
import { EmptyState } from '../../shared/ui/EmptyState'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { Panel } from '../../shared/ui/Panel'
import { Table } from '../../shared/ui/Table'
import { TextField } from '../../shared/ui/TextField'
import { useClinicTimeZone } from '../auth/api'
import { formatPrice, readNumber } from '../catalog/numbers'
import { recordPayment, type Appointment } from './api'
import { useRecordListMutation } from './useRecordListMutation'

/** The total and balance of the server, the payments of an appointment, and the form to record one (BR-11). */
export function Payments({ appointment }: { appointment: Appointment }) {
  const timeZone = useClinicTimeZone()

  return (
    <Panel id="payments" title="Payments">
      <div className="mt-3 flex flex-col gap-1 border-b border-line pb-3">
        <p className="text-muted">Total: {formatPrice(appointment.total)}</p>
        <p className="text-section font-semibold">Balance: {formatPrice(appointment.balance)}</p>
      </div>
      {appointment.payments.length === 0 ? (
        <EmptyState message="No payments are recorded." />
      ) : (
        <div className="-mx-3">
          <Table
            labelledBy="payments"
            rows={appointment.payments}
            rowKey={(payment) => payment.id}
            columns={[
              { header: 'Date', cell: (payment) => formatDateTime(payment.date, timeZone) },
              { header: 'Amount', cell: (payment) => formatPrice(payment.amount) },
              { header: 'Recorded by', cell: (payment) => payment.recordedByName },
            ]}
          />
        </div>
      )}
      <PaymentForm appointment={appointment} />
    </Panel>
  )
}

// Stays in place when the server no longer allows a payment, so that the message of a refused one is still shown.
function PaymentForm({ appointment }: { appointment: Appointment }) {
  const [amount, setAmount] = useState('')
  // The amount for which a confirmation is being asked.
  const [confirming, setConfirming] = useState<number | null>(null)
  const record = useRecordListMutation(appointment.id, (value: number | null) => recordPayment(appointment.id, value))
  const amountErrors = record.error instanceof ApiError ? record.error.fieldErrors.amount : undefined
  const message = record.error && !amountErrors && <ErrorMessage message={record.error.message} />

  if (!appointment.canRecordPayment) {
    return message ? <div className="mt-3">{message}</div> : null
  }

  function submit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault()
    record.reset()
    const value = readNumber(amount)
    // Text that is not a number records nothing, so the server can say what is wrong without a confirmation.
    if (value === null) {
      record.mutate(value)
    } else {
      setConfirming(value)
    }
  }

  function confirm(value: number) {
    record.mutate(value, { onSuccess: () => setAmount(''), onSettled: () => setConfirming(null) })
  }

  // Never shows a rounded amount: one with too many decimal places is shown as entered, and the server refuses it.
  const shownAmount =
    confirming !== null && Number(formatPrice(confirming)) === confirming ? formatPrice(confirming) : amount.trim()

  return (
    <>
      <form noValidate onSubmit={submit} className="mt-3 flex flex-col gap-3 border-t border-line pt-4">
        {message}
        <TextField
          label="Payment amount"
          inputMode="decimal"
          value={amount}
          onChange={(event) => setAmount(event.target.value)}
          errors={amountErrors}
        />
        <Button type="submit" disabled={record.isPending}>
          {record.isPending ? 'Recording…' : 'Record payment'}
        </Button>
      </form>
      {confirming !== null && (
        <ConfirmDialog
          title="Record payment"
          // A refused payment closes the dialog, and its message is shown by the form.
          error={null}
          isPending={record.isPending}
          onSubmit={() => confirm(confirming)}
          onClose={() => setConfirming(null)}
        >
          <p>Amount: {shownAmount}</p>
          <p>A payment cannot be changed or deleted.</p>
        </ConfirmDialog>
      )}
    </>
  )
}
