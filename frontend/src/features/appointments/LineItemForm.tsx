import { useState, type SubmitEvent } from 'react'
import { ApiError } from '../../shared/api/ApiError'
import { Button } from '../../shared/ui/Button'
import { EmptyState } from '../../shared/ui/EmptyState'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { ErrorState } from '../../shared/ui/ErrorState'
import { LoadingState } from '../../shared/ui/LoadingState'
import { SelectField } from '../../shared/ui/SelectField'
import { TextField } from '../../shared/ui/TextField'
import { useMedications, useServices } from '../catalog/api'
import { formatPrice, readNumber } from '../catalog/numbers'
import { addLineItem, type NewLineItem } from './api'
import { useRecordListMutation } from './useRecordListMutation'

/** Adds an active service or medication of the price list (BR-17). */
export function LineItemForm({ appointmentId }: { appointmentId: string }) {
  const services = useServices()
  const medications = useMedications()
  // "service:" or "medication:" and the ID.
  const [choice, setChoice] = useState('')
  const [quantity, setQuantity] = useState('1')
  const add = useRecordListMutation(appointmentId, (item: NewLineItem) => addLineItem(appointmentId, item))

  const loadError = services.error ?? medications.error
  if (!services.data || !medications.data) {
    return loadError ? (
      <ErrorState
        message={loadError.message}
        onRetry={() => {
          void services.refetch()
          void medications.refetch()
        }}
      />
    ) : (
      <LoadingState />
    )
  }

  const activeServices = services.data.filter((service) => service.isActive)
  const activeMedications = medications.data.filter((medication) => medication.isActive)
  if (activeServices.length === 0 && activeMedications.length === 0) {
    return <EmptyState message="The price list has no active services or medications." />
  }

  const fieldErrors = add.error instanceof ApiError ? add.error.fieldErrors : {}
  const itemErrors = fieldErrors.serviceId ?? fieldErrors.medicationId

  function submit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault()
    const [kind, id] = choice.split(':')
    add.mutate(
      {
        serviceId: kind === 'service' ? id : null,
        medicationId: kind === 'medication' ? id : null,
        quantity: readNumber(quantity),
      },
      {
        onSuccess: () => {
          setChoice('')
          setQuantity('1')
        },
      },
    )
  }

  return (
    <form noValidate onSubmit={submit} className="mt-3 flex flex-col gap-3 border-t border-line pt-4">
      {add.error && !itemErrors && !fieldErrors.quantity && <ErrorMessage message={add.error.message} />}
      <div className="grid items-start gap-3 sm:grid-cols-[minmax(0,1fr)_6rem_auto]">
      <SelectField
        label="Service or medication"
        value={choice}
        onChange={(event) => setChoice(event.target.value)}
        errors={itemErrors}
      >
        <option value="">Choose an item</option>
        <optgroup label="Services">
          {activeServices.map((service) => (
            <option key={service.id} value={`service:${service.id}`}>
              {service.name} ({formatPrice(service.price)})
            </option>
          ))}
        </optgroup>
        <optgroup label="Medications">
          {activeMedications.map((medication) => (
            <option key={medication.id} value={`medication:${medication.id}`}>
              {medication.name}, {medication.dosageForm} ({formatPrice(medication.salePrice)})
            </option>
          ))}
        </optgroup>
      </SelectField>
      <TextField
        label="Quantity"
        inputMode="decimal"
        value={quantity}
        onChange={(event) => setQuantity(event.target.value)}
        errors={fieldErrors.quantity}
      />
        <div className="flex flex-col sm:pt-6">
          <Button variant="secondary" type="submit" disabled={add.isPending}>
            {add.isPending ? 'Adding…' : 'Add item'}
          </Button>
        </div>
      </div>
    </form>
  )
}
