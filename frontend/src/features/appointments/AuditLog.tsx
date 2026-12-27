import { formatDateTime } from '../../shared/clinicTime'
import { EmptyState } from '../../shared/ui/EmptyState'
import { ErrorState } from '../../shared/ui/ErrorState'
import { LoadingState } from '../../shared/ui/LoadingState'
import { Panel } from '../../shared/ui/Panel'
import { Table } from '../../shared/ui/Table'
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
    <Panel id="audit-log" title="Audit log">
      {entries.isPending && <LoadingState />}
      {entries.error && (
        <div className="mt-3">
          <ErrorState message={entries.error.message} onRetry={() => void entries.refetch()} />
        </div>
      )}
      {entries.data?.length === 0 && <EmptyState message="No changes are recorded." />}
      {entries.data && entries.data.length > 0 && (
        <div className="mt-2 -mx-3">
          <Table
            labelledBy="audit-log"
            rows={entries.data}
            rowKey={(entry) => entry.id}
            columns={[
              { header: 'Time', cell: (entry) => formatDateTime(entry.time, timeZone) },
              { header: 'User', cell: (entry) => entry.userName },
              { header: 'Action', cell: (entry) => actionNames[entry.action] },
              { header: 'Old value', cell: (entry) => displayValue(entry.oldValue) },
              { header: 'New value', cell: (entry) => displayValue(entry.newValue) },
              { header: 'Reason', cell: (entry) => <span className="whitespace-pre-wrap">{entry.reason}</span> },
            ]}
          />
        </div>
      )}
    </Panel>
  )
}
