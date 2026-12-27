import { useState } from 'react'
import { ApiError } from '../../shared/api/ApiError'
import { ConfirmDialog } from '../../shared/ui/ConfirmDialog'
import { EmptyState } from '../../shared/ui/EmptyState'
import { Panel } from '../../shared/ui/Panel'
import { dangerLinkClass, linkClass } from '../../shared/ui/styles'
import { Table, type Column } from '../../shared/ui/Table'
import { changePrescription, removePrescription, type Appointment, type Prescription } from './api'
import { PrescriptionForm } from './PrescriptionForm'
import { PrescriptionInputs } from './PrescriptionInputs'
import { toPrescriptionFields } from './prescriptionText'
import { useRecordListMutation } from './useRecordListMutation'

/**
 * The prescriptions of an appointment. They can be changed when the server says that the signed-in user may change the
 * medical record (BR-6).
 */
export function Prescriptions({ appointment }: { appointment: Appointment }) {
  // The prescription in the open dialog.
  const [editing, setEditing] = useState<Prescription | null>(null)
  const [removing, setRemoving] = useState<Prescription | null>(null)
  const remove = useRecordListMutation(appointment.id, (id: string) => removePrescription(appointment.id, id))
  const canEdit = appointment.canEditMedicalRecord

  const columns: Column<Prescription>[] = [
    {
      header: 'Medication',
      cell: (prescription) => (
        <>
          {prescription.medicationName}, {prescription.dosageForm}
        </>
      ),
    },
    { header: 'Dosage', cell: (prescription) => prescription.dosage },
    { header: 'Frequency', cell: (prescription) => prescription.frequency },
    { header: 'Days', cell: (prescription) => prescription.durationDays },
  ]
  if (canEdit) {
    columns.push({
      header: 'Actions',
      cell: (prescription) => (
        <div className="flex flex-wrap gap-x-4 gap-y-1">
          <button type="button" className={linkClass} onClick={() => setEditing(prescription)}>
            Edit <span className="sr-only">prescription of {prescription.medicationName}</span>
          </button>
          <button
            type="button"
            className={dangerLinkClass}
            onClick={() => {
              remove.reset()
              setRemoving(prescription)
            }}
          >
            Remove <span className="sr-only">prescription of {prescription.medicationName}</span>
          </button>
        </div>
      ),
    })
  }

  return (
    <Panel id="prescriptions" title="Prescriptions">
      {appointment.prescriptions.length === 0 ? (
        <EmptyState message="Nothing is prescribed." />
      ) : (
        <div className="mt-2 -mx-3">
          <Table
            labelledBy="prescriptions"
            columns={columns}
            rows={appointment.prescriptions}
            rowKey={(prescription) => prescription.id}
          />
        </div>
      )}
      {canEdit && <PrescriptionForm appointmentId={appointment.id} />}
      {editing && (
        <EditPrescriptionDialog appointmentId={appointment.id} prescription={editing} onClose={() => setEditing(null)} />
      )}
      {removing && (
        <ConfirmDialog
          variant="danger"
          title="Remove prescription"
          error={remove.error}
          isPending={remove.isPending}
          onSubmit={() => remove.mutate(removing.id, { onSuccess: () => setRemoving(null) })}
          onClose={() => setRemoving(null)}
        >
          <p>The prescription of {removing.medicationName} will be removed from the appointment.</p>
        </ConfirmDialog>
      )}
    </Panel>
  )
}

interface EditPrescriptionDialogProps {
  appointmentId: string
  prescription: Prescription
  onClose: () => void
}

/** Changes everything but the medication (A20). */
function EditPrescriptionDialog({ appointmentId, prescription, onClose }: EditPrescriptionDialogProps) {
  const [text, setText] = useState({
    dosage: prescription.dosage,
    frequency: prescription.frequency,
    durationDays: String(prescription.durationDays),
  })
  const change = useRecordListMutation(appointmentId, () =>
    changePrescription(appointmentId, prescription.id, toPrescriptionFields(text)),
  )
  const fieldErrors = change.error instanceof ApiError ? change.error.fieldErrors : {}

  return (
    <ConfirmDialog
      title="Save prescription"
      error={Object.keys(fieldErrors).length === 0 ? change.error : null}
      isPending={change.isPending}
      onSubmit={() => change.mutate(undefined, { onSuccess: onClose })}
      onClose={onClose}
    >
      <p>
        {prescription.medicationName}, {prescription.dosageForm}
      </p>
      <PrescriptionInputs value={text} onChange={setText} errors={fieldErrors} />
    </ConfirmDialog>
  )
}
