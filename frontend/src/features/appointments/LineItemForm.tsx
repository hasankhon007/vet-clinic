import { useState, type SubmitEvent } from 'react'
import { ApiError } from '../../shared/api/ApiError'
import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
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
      <div className="mt-4 flex flex-col items-start gap-2">
        <ErrorMessage message={loadError.message} />
        <Button
          onClick={() => {
            void services.refetch()
            void medications.refetch()
          }}
        >
          Try again
        </Button>
      </div>
    ) : (
      <LoadingState />
    )
  }

  const activeServices = services.data.filter((service) => service.isActive)
  const activeMedications = medications.data.filter((medication) => medication.isActive)
  if (activeServices.length === 0 && activeMedications.length === 0) {
    return <p className="mt-4 text-slate-600">The price list has no active services or medications.</p>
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
    <form noValidate onSubmit={submit} className="mt-4 flex max-w-xl flex-col items-start gap-4">
      {add.error && !itemErrors && !fieldErrors.quantity && <ErrorMessage message={add.error.message} />}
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
      <Button type="submit" disabled={add.isPending}>
        {add.isPending ? 'Adding…' : 'Add item'}
      </Button>
    </form>
  )
}
