import { useState } from 'react'
import { ApiError } from '../../shared/api/ApiError'
import { Button } from '../../shared/ui/Button'
import { ConfirmDialog } from '../../shared/ui/ConfirmDialog'
import { EmptyState } from '../../shared/ui/EmptyState'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { Panel } from '../../shared/ui/Panel'
import { dangerLinkClass } from '../../shared/ui/styles'
import { Table, type Column } from '../../shared/ui/Table'
import { TextField } from '../../shared/ui/TextField'
import { formatPrice, readNumber } from '../catalog/numbers'
import { changeLineItem, removeLineItem, type Appointment, type LineItem } from './api'
import { LineItemForm } from './LineItemForm'
import { useRecordListMutation } from './useRecordListMutation'

/**
 * The services and medications of an appointment. They can be changed when the server says that the signed-in user may
 * change the medical record (BR-6).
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

  const columns: Column<LineItem>[] = [
    {
      header: 'Item',
      cell: (item) => (
        <>
          {item.name}
          {showCodes && ` (${item.code})`}
        </>
      ),
    },
    {
      header: 'Quantity',
      cell: (item) =>
        canEdit ? (
          <QuantityForm
            item={item}
            errors={change.variables?.id === item.id ? quantityErrors : undefined}
            isPending={change.isPending}
            onSave={(quantity) => change.mutate({ id: item.id, quantity })}
          />
        ) : (
          item.quantity
        ),
    },
    { header: 'Unit price', cell: (item) => <span className="whitespace-nowrap">{formatPrice(item.unitPrice)}</span> },
    { header: 'Amount', cell: (item) => <span className="whitespace-nowrap">{formatPrice(item.amount)}</span> },
    { header: 'Performer', cell: (item) => item.performerName },
  ]
  if (canEdit) {
    columns.push({
      header: 'Actions',
      cell: (item) => (
        <button
          type="button"
          className={dangerLinkClass}
          onClick={() => {
            remove.reset()
            setRemoving(item)
          }}
        >
          Remove <span className="sr-only">{item.name}</span>
        </button>
      ),
    })
  }

  return (
    <Panel id="line-items" title="Services and medications">
      {change.error && !quantityErrors && (
        <div className="mt-3">
          <ErrorMessage message={change.error.message} />
        </div>
      )}
      {appointment.lineItems.length === 0 ? (
        <EmptyState message="No services or medications are added." />
      ) : (
        <div className="mt-2 -mx-3">
          <Table labelledBy="line-items" columns={columns} rows={appointment.lineItems} rowKey={(item) => item.id} />
        </div>
      )}
      {canEdit && <LineItemForm appointmentId={appointment.id} />}
      {removing && (
        <ConfirmDialog
          variant="danger"
          title="Remove item"
          error={remove.error}
          isPending={remove.isPending}
          onSubmit={() => remove.mutate(removing.id, { onSuccess: () => setRemoving(null) })}
          onClose={() => setRemoving(null)}
        >
          <p>{removing.name} will be removed from the appointment.</p>
        </ConfirmDialog>
      )}
    </Panel>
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
      className="flex items-start gap-2"
    >
      <div className="w-20">
        <TextField
          label={`Quantity of ${item.name}`}
          hideLabel
          inputMode="decimal"
          value={quantity}
          onChange={(event) => setQuantity(event.target.value)}
          errors={errors}
        />
      </div>
      <Button variant="secondary" type="submit" disabled={isPending} aria-label={`Save quantity of ${item.name}`}>
        Save
      </Button>
    </form>
  )
}
