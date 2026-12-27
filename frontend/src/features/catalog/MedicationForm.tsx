import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { ApiError } from '../../shared/api/ApiError'
import { FieldGroup } from '../../shared/ui/FieldGroup'
import { FormCard } from '../../shared/ui/FormCard'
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

  return (
    <FormCard onSubmit={() => save.mutate()} error={save.error} isPending={save.isPending} cancelTo="/medications">
      <FieldGroup title="Medication">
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
      </FieldGroup>
      <FieldGroup title="Prices">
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
      </FieldGroup>
    </FormCard>
  )
}
