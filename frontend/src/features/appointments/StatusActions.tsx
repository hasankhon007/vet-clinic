import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Button } from '../../shared/ui/Button'
import { ConfirmDialog } from '../../shared/ui/ConfirmDialog'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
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

/** Offers the transitions that the server returned for the signed-in user. The server decides about them (BR-1). */
export function StatusActions({ appointment }: { appointment: Appointment }) {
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
    <section aria-labelledby="status-actions" className="mt-8 flex flex-col items-start gap-4">
      <h2 id="status-actions" className="text-xl font-semibold">
        Change status
      </h2>
      {change.error && !askingFor && <ErrorMessage message={change.error.message} />}
      <div className="flex flex-wrap gap-4">
        {appointment.availableTransitions.map((transition) => (
          <Button
            key={transition.to}
            disabled={change.isPending}
            onClick={() => {
              // Closing needs no reason, but it cannot be undone.
              if (transition.requiresReason || transition.to === 'Closed') {
                change.reset()
                setAskingFor(transition)
              } else {
                change.mutate({ to: transition.to, reason: null })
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
          onSubmit={(reason) => change.mutate({ to: askingFor.to, reason })}
          onClose={closeDialog}
        />
      )}
      {askingFor && !askingFor.requiresReason && (
        <ConfirmDialog
          title={`Move to ${statusNames[askingFor.to]}`}
          error={change.error}
          isPending={change.isPending}
          onSubmit={() => change.mutate({ to: askingFor.to, reason: null })}
          onClose={closeDialog}
        >
          <p>This cannot be undone.</p>
        </ConfirmDialog>
      )}
    </section>
  )
}
