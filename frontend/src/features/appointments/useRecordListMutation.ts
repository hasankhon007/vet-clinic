import { useMutation, useQueryClient } from '@tanstack/react-query'
import { medicationsKey, servicesKey } from '../catalog/api'
import { appointmentKey, appointmentsKey, type Appointment } from './api'

/** A change of the line items, prescriptions or payments. Each answers with the appointment, which has the new list. */
export function useRecordListMutation<T>(appointmentId: string, mutationFn: (variables: T) => Promise<Appointment>) {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn,
    onSuccess: (updated) => {
      // Only when the page is still open, so that no outdated copy is kept for later.
      queryClient.setQueryData<Appointment>(appointmentKey(appointmentId), (shown) => shown && updated)
    },
    // Refreshes the page and the audit log. After a failure too: a 409 can mean that somebody else changed the
    // status or deactivated the item.
    onSettled: () => {
      void queryClient.invalidateQueries({ queryKey: appointmentsKey })
      void queryClient.invalidateQueries({ queryKey: servicesKey })
      void queryClient.invalidateQueries({ queryKey: medicationsKey })
    },
  })
}
