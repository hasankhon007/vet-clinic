import { formatDateTime } from '../../shared/clinicTime'
import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { LoadingState } from '../../shared/ui/LoadingState'
import { useClinicTimeZone } from '../auth/api'
import { appointmentStatuses, useAuditLog, type AuditEntry } from './api'
import { statusNames } from './statusNames'

const actionNames: Record<AuditEntry['action'], string> = {
  Booked: 'Booked',
  StatusChanged: 'Status changed',
  LineItemAdded: 'Line item added',
  LineItemQuantityChanged: 'Line item changed',
  LineItemRemoved: 'Line item removed',
  PaymentRecorded: 'Payment recorded',
}

// The API sends a status by its name in code.
function displayValue(value: string | null): string | null {
  const status = appointmentStatuses.find((name) => name === value)
  return status ? statusNames[status] : value
}

/** Who changed the appointment, when and why (A5). Only administrators may read it. */
export function AuditLog({ appointmentId }: { appointmentId: string }) {
  const timeZone = useClinicTimeZone()
  const entries = useAuditLog(appointmentId)

  return (
    <section aria-labelledby="audit-log" className="mt-8">
      <h2 id="audit-log" className="text-xl font-semibold">
        Audit log
      </h2>
      {entries.isPending && <LoadingState />}
      {entries.error && (
        <div className="mt-4 flex flex-col items-start gap-2">
          <ErrorMessage message={entries.error.message} />
          <Button onClick={() => void entries.refetch()}>Try again</Button>
        </div>
      )}
      {entries.data?.length === 0 && <p className="mt-4 text-slate-600">No changes are recorded.</p>}
      {entries.data && entries.data.length > 0 && (
        <div className="mt-4 overflow-x-auto">
          <table aria-labelledby="audit-log" className="w-full text-left">
            <thead>
              <tr className="border-b border-slate-300">
                <th scope="col" className="py-2 pr-4">Time</th>
                <th scope="col" className="py-2 pr-4">User</th>
                <th scope="col" className="py-2 pr-4">Action</th>
                <th scope="col" className="py-2 pr-4">Old value</th>
                <th scope="col" className="py-2 pr-4">New value</th>
                <th scope="col" className="py-2">Reason</th>
              </tr>
            </thead>
            <tbody>
              {entries.data.map((entry) => (
                <tr key={entry.id} className="border-b border-slate-200">
                  <td className="py-2 pr-4">{formatDateTime(entry.time, timeZone)}</td>
                  <td className="py-2 pr-4">{entry.userName}</td>
                  <td className="py-2 pr-4">{actionNames[entry.action]}</td>
                  <td className="py-2 pr-4">{displayValue(entry.oldValue)}</td>
                  <td className="py-2 pr-4">{displayValue(entry.newValue)}</td>
                  <td className="py-2 whitespace-pre-wrap">{entry.reason}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  )
}
