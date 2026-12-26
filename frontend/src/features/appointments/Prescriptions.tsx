import { useState } from 'react'
import { ApiError } from '../../shared/api/ApiError'
import { ConfirmDialog } from '../../shared/ui/ConfirmDialog'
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

  return (
    <section aria-labelledby="prescriptions" className="mt-8">
      <h2 id="prescriptions" className="text-xl font-semibold">
        Prescriptions
      </h2>
      {appointment.prescriptions.length === 0 ? (
        <p className="mt-4 text-slate-600">Nothing is prescribed.</p>
      ) : (
        <div className="mt-4 overflow-x-auto">
          <table aria-labelledby="prescriptions" className="w-full text-left">
            <thead>
              <tr className="border-b border-slate-300">
                <th scope="col" className="py-2 pr-4">Medication</th>
                <th scope="col" className="py-2 pr-4">Dosage</th>
                <th scope="col" className="py-2 pr-4">Frequency</th>
                <th scope="col" className="py-2 pr-4">Days</th>
                {canEdit && <th scope="col" className="py-2">Actions</th>}
              </tr>
            </thead>
            <tbody>
              {appointment.prescriptions.map((prescription) => (
                <tr key={prescription.id} className="border-b border-slate-200">
                  <td className="py-2 pr-4">
                    {prescription.medicationName}, {prescription.dosageForm}
                  </td>
                  <td className="py-2 pr-4">{prescription.dosage}</td>
                  <td className="py-2 pr-4">{prescription.frequency}</td>
                  <td className="py-2 pr-4">{prescription.durationDays}</td>
                  {canEdit && (
                    <td className="py-2">
                      <div className="flex flex-wrap gap-4">
                        <button type="button" className="text-teal-700 underline" onClick={() => setEditing(prescription)}>
                          Edit prescription of {prescription.medicationName}
                        </button>
                        <button
                          type="button"
                          className="text-teal-700 underline"
                          onClick={() => {
                            remove.reset()
                            setRemoving(prescription)
                          }}
                        >
                          Remove prescription of {prescription.medicationName}
                        </button>
                      </div>
                    </td>
                  )}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {canEdit && <PrescriptionForm appointmentId={appointment.id} />}
      {editing && (
        <EditPrescriptionDialog appointmentId={appointment.id} prescription={editing} onClose={() => setEditing(null)} />
      )}
      {removing && (
        <ConfirmDialog
          title="Remove prescription"
          error={remove.error}
          isPending={remove.isPending}
          onSubmit={() => remove.mutate(removing.id, { onSuccess: () => setRemoving(null) })}
          onClose={() => setRemoving(null)}
        >
          <p>The prescription of {removing.medicationName} will be removed from the appointment.</p>
        </ConfirmDialog>
      )}
    </section>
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
