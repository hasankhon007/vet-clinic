import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Button } from '../../shared/ui/Button'
import { ConfirmDialog } from '../../shared/ui/ConfirmDialog'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { Panel } from '../../shared/ui/Panel'
import type { ButtonVariant } from '../../shared/ui/styles'
import {
  appointmentKey,
  appointmentsKey,
  changeStatus,
  type Appointment,
  type AppointmentStatus,
  type AvailableTransition,
} from './api'
import { ReasonDialog } from './ReasonDialog'
import { statusNames } from './statusNames'

interface StatusActionsProps {
  appointment: Appointment
  /** Whether the medical record form has changes that are not saved. */
  hasUnsavedRecord: boolean
  /** Called after a change to a status in which the medical record cannot be edited. */
  onRecordClosed: () => void
}

/** Offers the transitions that the server returned for the signed-in user. The server decides about them (BR-1). */
export function StatusActions({ appointment, hasUnsavedRecord, onRecordClosed }: StatusActionsProps) {
  const queryClient = useQueryClient()
  // The transition for which the reason or a confirmation is being asked.
  const [askingFor, setAskingFor] = useState<AvailableTransition | null>(null)

  const change = useMutation({
    mutationFn: ({ to, reason }: { to: AppointmentStatus; reason: string | null }) =>
      changeStatus(appointment.id, to, reason),
    onSuccess: (updated) => {
      // Only when the page is still open, so that no outdated copy is kept for later.
      queryClient.setQueryData<Appointment>(appointmentKey(appointment.id), (shown) => shown && updated)
      setAskingFor(null)
    },
    // Refreshes the page, the audit log and the table. Also after a failure: a 409 can mean that somebody else
    // changed the appointment.
    onSettled: () => {
      void queryClient.invalidateQueries({ queryKey: appointmentsKey })
    },
  })

  function send(to: AppointmentStatus, reason: string | null) {
    change.mutate(
      { to, reason },
      {
        onSuccess: (updated) => {
          if (!updated.canEditMedicalRecord) {
            onRecordClosed()
          }
        },
      },
    )
  }

  // The form can be left over from a refused save. Going back to In progress keeps it, so that it can be saved then.
  function losesRecord(to: AppointmentStatus) {
    return hasUnsavedRecord && to !== 'InProgress'
  }

  const lossWarning = askingFor && losesRecord(askingFor.to) && (
    <p>Unsaved changes in the medical record will be lost.</p>
  )

  // A change that needs no reason is the usual next step.
  function variant({ to, requiresReason }: AvailableTransition): ButtonVariant {
    if (to === 'Cancelled') {
      return 'danger'
    }
    return requiresReason ? 'secondary' : 'primary'
  }

  function closeDialog() {
    setAskingFor(null)
    // A request that is still running keeps its result, which is then shown on the page.
    if (!change.isPending) {
      change.reset()
    }
  }

  if (appointment.availableTransitions.length === 0 && !change.error && !askingFor) {
    return null
  }

  return (
    <Panel id="status-actions" title="Change status">
      <div data-focus-scope className="mt-3 flex flex-col gap-3">
      {change.error && !askingFor && <ErrorMessage message={change.error.message} />}
      <div className="flex flex-col gap-2">
        {appointment.availableTransitions.map((transition) => (
          <Button
            key={transition.to}
            variant={variant(transition)}
            disabled={change.isPending}
            onClick={() => {
              // Closing needs no reason, but it cannot be undone.
              if (transition.requiresReason || transition.to === 'Closed' || losesRecord(transition.to)) {
                change.reset()
                setAskingFor(transition)
              } else {
                send(transition.to, null)
              }
            }}
          >
            Move to {statusNames[transition.to]}
          </Button>
        ))}
      </div>
      {askingFor?.requiresReason && (
        <ReasonDialog
          title={`Move to ${statusNames[askingFor.to]}`}
          error={change.error}
          isPending={change.isPending}
          variant={variant(askingFor)}
          onSubmit={(reason) => send(askingFor.to, reason)}
          onClose={closeDialog}
        >
          {lossWarning}
        </ReasonDialog>
      )}
      {askingFor && !askingFor.requiresReason && (
        <ConfirmDialog
          title={`Move to ${statusNames[askingFor.to]}`}
          error={change.error}
          isPending={change.isPending}
          onSubmit={() => send(askingFor.to, null)}
          onClose={closeDialog}
        >
          {askingFor.to === 'Closed' && <p>This cannot be undone.</p>}
          {lossWarning}
        </ConfirmDialog>
      )}
      </div>
    </Panel>
  )
}
