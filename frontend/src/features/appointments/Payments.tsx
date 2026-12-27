import { useState, type SubmitEvent } from 'react'
import { ApiError } from '../../shared/api/ApiError'
import { formatDateTime } from '../../shared/clinicTime'
import { Button } from '../../shared/ui/Button'
import { ConfirmDialog } from '../../shared/ui/ConfirmDialog'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { TextField } from '../../shared/ui/TextField'
import { useClinicTimeZone } from '../auth/api'
import { formatPrice, readNumber } from '../catalog/numbers'
import { recordPayment, type Appointment } from './api'
import { useRecordListMutation } from './useRecordListMutation'

/** The payments of an appointment with the balance of the server, and the form to record one (BR-11). */
export function Payments({ appointment }: { appointment: Appointment }) {
  const timeZone = useClinicTimeZone()

  return (
    <section aria-labelledby="payments" className="mt-8">
      <h2 id="payments" className="text-xl font-semibold">
        Payments
      </h2>
      {appointment.payments.length === 0 ? (
        <p className="mt-4 text-slate-600">No payments are recorded.</p>
      ) : (
        <div className="mt-4 overflow-x-auto">
          <table aria-labelledby="payments" className="w-full text-left">
            <thead>
              <tr className="border-b border-slate-300">
                <th scope="col" className="py-2 pr-4">Date</th>
                <th scope="col" className="py-2 pr-4">Amount</th>
                <th scope="col" className="py-2">Recorded by</th>
              </tr>
            </thead>
            <tbody>
              {appointment.payments.map((payment) => (
                <tr key={payment.id} className="border-b border-slate-200">
                  <td className="py-2 pr-4">{formatDateTime(payment.date, timeZone)}</td>
                  <td className="py-2 pr-4">{formatPrice(payment.amount)}</td>
                  <td className="py-2">{payment.recordedByName}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      <p className="mt-4 font-semibold">Balance: {formatPrice(appointment.balance)}</p>
      <PaymentForm appointment={appointment} />
    </section>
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
    return message ? <div className="mt-4">{message}</div> : null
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
      <form noValidate onSubmit={submit} className="mt-4 flex max-w-xl flex-col items-start gap-4">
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
