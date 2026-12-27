import { useState } from 'react'
import { ApiError } from '../../shared/api/ApiError'
import { Button } from '../../shared/ui/Button'
import { ConfirmDialog } from '../../shared/ui/ConfirmDialog'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { TextField } from '../../shared/ui/TextField'
import { formatPrice, readNumber } from '../catalog/numbers'
import { changeLineItem, removeLineItem, type Appointment, type LineItem } from './api'
import { LineItemForm } from './LineItemForm'
import { useRecordListMutation } from './useRecordListMutation'

/**
 * The services and medications of an appointment with the total of the server. They can be changed when the server says
 * that the signed-in user may change the medical record (BR-6).
 */
export function LineItems({ appointment, showCodes = true }: { appointment: Appointment; showCodes?: boolean }) {
  // The item whose removal is being confirmed.
  const [removing, setRemoving] = useState<LineItem | null>(null)
  const change = useRecordListMutation(appointment.id, ({ id, quantity }: { id: string; quantity: number | null }) =>
    changeLineItem(appointment.id, id, quantity),
  )
  const remove = useRecordListMutation(appointment.id, (id: string) => removeLineItem(appointment.id, id))
  const canEdit = appointment.canEditMedicalRecord
  const quantityErrors = change.error instanceof ApiError ? change.error.fieldErrors.quantity : undefined

  return (
    <section aria-labelledby="line-items" className="mt-8">
      <h2 id="line-items" className="text-xl font-semibold">
        Services and medications
      </h2>
      {change.error && !quantityErrors && (
        <div className="mt-4">
          <ErrorMessage message={change.error.message} />
        </div>
      )}
      {appointment.lineItems.length === 0 ? (
        <p className="mt-4 text-slate-600">No services or medications are added.</p>
      ) : (
        <div className="mt-4 overflow-x-auto">
          <table aria-labelledby="line-items" className="w-full text-left">
            <thead>
              <tr className="border-b border-slate-300">
                <th scope="col" className="py-2 pr-4">Item</th>
                <th scope="col" className="py-2 pr-4">Quantity</th>
                <th scope="col" className="py-2 pr-4">Unit price</th>
                <th scope="col" className="py-2 pr-4">Amount</th>
                <th scope="col" className="py-2 pr-4">Performer</th>
                {canEdit && <th scope="col" className="py-2">Actions</th>}
              </tr>
            </thead>
            <tbody>
              {appointment.lineItems.map((item) => (
                <tr key={item.id} className="border-b border-slate-200">
                  <td className="py-2 pr-4">
                    {item.name}
                    {showCodes && ` (${item.code})`}
                  </td>
                  <td className="py-2 pr-4">
                    {canEdit ? (
                      <QuantityForm
                        item={item}
                        errors={change.variables?.id === item.id ? quantityErrors : undefined}
                        isPending={change.isPending}
                        onSave={(quantity) => change.mutate({ id: item.id, quantity })}
                      />
                    ) : (
                      item.quantity
                    )}
                  </td>
                  <td className="py-2 pr-4">{formatPrice(item.unitPrice)}</td>
                  <td className="py-2 pr-4">{formatPrice(item.amount)}</td>
                  <td className="py-2 pr-4">{item.performerName}</td>
                  {canEdit && (
                    <td className="py-2">
                      <button
                        type="button"
                        className="text-teal-700 underline"
                        onClick={() => {
                          remove.reset()
                          setRemoving(item)
                        }}
                      >
                        Remove {item.name}
                      </button>
                    </td>
                  )}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      <p className="mt-4 font-semibold">Total: {formatPrice(appointment.total)}</p>
      {canEdit && <LineItemForm appointmentId={appointment.id} />}
      {removing && (
        <ConfirmDialog
          title="Remove item"
          error={remove.error}
          isPending={remove.isPending}
          onSubmit={() => remove.mutate(removing.id, { onSuccess: () => setRemoving(null) })}
          onClose={() => setRemoving(null)}
        >
          <p>{removing.name} will be removed from the appointment.</p>
        </ConfirmDialog>
      )}
    </section>
  )
}

interface QuantityFormProps {
  item: LineItem
  errors?: string[]
  isPending: boolean
  onSave: (quantity: number | null) => void
}

function QuantityForm({ item, errors, isPending, onSave }: QuantityFormProps) {
  const [quantity, setQuantity] = useState(String(item.quantity))

  return (
    <form
      noValidate
      onSubmit={(event) => {
        event.preventDefault()
        onSave(readNumber(quantity))
      }}
      className="flex items-end gap-2"
    >
      <TextField
        label={`Quantity of ${item.name}`}
        inputMode="decimal"
        value={quantity}
        onChange={(event) => setQuantity(event.target.value)}
        errors={errors}
      />
      <Button type="submit" disabled={isPending} aria-label={`Save quantity of ${item.name}`}>
        Save
      </Button>
    </form>
  )
}
