import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState, type SubmitEvent } from 'react'
import { Link, useNavigate } from 'react-router'
import { ApiError } from '../../shared/api/ApiError'
import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { TextField } from '../../shared/ui/TextField'
import { createMedication, medicationsKey, updateMedication, type Medication } from './api'
import { formatPrice, readNumber } from './numbers'

/** Creates a medication, or edits the given one. The active flag is changed in the list. */
export function MedicationForm({ medication }: { medication?: Medication }) {
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const [sku, setSku] = useState(medication?.sku ?? '')
  const [name, setName] = useState(medication?.name ?? '')
  const [dosageForm, setDosageForm] = useState(medication?.dosageForm ?? '')
  const [purchasePrice, setPurchasePrice] = useState(medication ? formatPrice(medication.purchasePrice) : '')
  const [salePrice, setSalePrice] = useState(medication ? formatPrice(medication.salePrice) : '')

  const save = useMutation({
    mutationFn: () => {
      const fields = {
        sku,
        name,
        dosageForm,
        purchasePrice: readNumber(purchasePrice),
        salePrice: readNumber(salePrice),
      }
      return medication ? updateMedication(medication.id, fields) : createMedication(fields)
    },
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: medicationsKey })
      await navigate('/medications')
    },
  })

  const fieldErrors = save.error instanceof ApiError ? save.error.fieldErrors : {}
  const hasFieldErrors = Object.keys(fieldErrors).length > 0

  function submit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault()
    save.mutate()
  }

  return (
    // noValidate: the server validates, and its messages are shown next to the fields.
    <form noValidate onSubmit={submit} className="mt-4 flex max-w-md flex-col gap-4">
      {save.error && !hasFieldErrors && <ErrorMessage message={save.error.message} />}

      <TextField
        label="SKU"
        value={sku}
        onChange={(event) => setSku(event.target.value)}
        errors={fieldErrors.sku}
      />
      <TextField
        label="Name"
        value={name}
        onChange={(event) => setName(event.target.value)}
        errors={fieldErrors.name}
      />
      <TextField
        label="Dosage form"
        value={dosageForm}
        onChange={(event) => setDosageForm(event.target.value)}
        errors={fieldErrors.dosageForm}
      />
      <TextField
        label="Purchase price"
        inputMode="decimal"
        value={purchasePrice}
        onChange={(event) => setPurchasePrice(event.target.value)}
        errors={fieldErrors.purchasePrice}
      />
      <TextField
        label="Sale price"
        inputMode="decimal"
        value={salePrice}
        onChange={(event) => setSalePrice(event.target.value)}
        errors={fieldErrors.salePrice}
      />

      <div className="flex items-center gap-4">
        <Button type="submit" disabled={save.isPending}>
          {save.isPending ? 'Saving…' : 'Save'}
        </Button>
        <Link to="/medications" className="text-teal-700 underline">
          Cancel
        </Link>
      </div>
    </form>
  )
}
