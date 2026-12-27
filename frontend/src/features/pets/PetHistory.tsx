import { Link } from 'react-router'
import { formatDateTime } from '../../shared/clinicTime'
import { ErrorState } from '../../shared/ui/ErrorState'
import { EmptyState } from '../../shared/ui/EmptyState'
import { LoadingState } from '../../shared/ui/LoadingState'
import { Panel } from '../../shared/ui/Panel'
import { linkClass } from '../../shared/ui/styles'
import { Table, type Column } from '../../shared/ui/Table'
import { StatusBadge } from '../appointments/StatusBadge'
import { useClinicTimeZone } from '../auth/api'
import { usePetHistory, type PetHistory as History } from './api'

interface PetHistoryProps {
  petId: string
  /** Where the pages of the single appointments are. */
  appointmentsPath?: string
}

/** The past visits, weights and vaccinations on the card of one pet. */
export function PetHistory({ petId, appointmentsPath = '/appointments' }: PetHistoryProps) {
  const history = usePetHistory(petId)

  if (history.data) {
    return <Sections history={history.data} appointmentsPath={appointmentsPath} />
  }

  return history.error ? (
    <ErrorState error={history.error} onRetry={() => void history.refetch()} />
  ) : (
    <LoadingState />
  )
}

function Sections({ history, appointmentsPath }: { history: History; appointmentsPath: string }) {
  const timeZone = useClinicTimeZone()
  const appointmentLink = (id: string, startTime: string) => (
    <Link to={`${appointmentsPath}/${id}`} className={linkClass}>
      {formatDateTime(startTime, timeZone)}
    </Link>
  )

  return (
    <div className="mt-section flex flex-col gap-section">
      <Section
        id="pet-appointments"
        title="Appointments"
        empty="This pet has no appointments yet."
        rows={history.appointments}
        rowKey={(appointment) => appointment.id}
        columns={[
          { header: 'Start', cell: (appointment) => appointmentLink(appointment.id, appointment.startTime) },
          { header: 'Veterinarian', cell: (appointment) => appointment.veterinarianName },
          { header: 'Status', cell: (appointment) => <StatusBadge status={appointment.status} /> },
          {
            header: 'Diagnosis',
            cell: (appointment) =>
              appointment.diagnosis && <span className="whitespace-pre-wrap">{appointment.diagnosis}</span>,
          },
        ]}
      />
      <Section
        id="pet-vaccinations"
        title="Vaccinations"
        empty="No vaccinations have been recorded."
        rows={history.vaccinations}
        rowKey={(vaccination) => vaccination.lineItemId}
        columns={[
          { header: 'Appointment', cell: (item) => appointmentLink(item.appointmentId, item.startTime) },
          { header: 'Vaccination', cell: (item) => item.name },
          { header: 'Quantity', numeric: true, cell: (item) => item.quantity },
        ]}
      />
      <Section
        id="pet-weights"
        title="Weight history"
        empty="No weight has been recorded."
        // The server sends the oldest first.
        rows={history.weights.toReversed()}
        rowKey={(weight) => weight.appointmentId}
        columns={[
          { header: 'Appointment', cell: (weight) => appointmentLink(weight.appointmentId, weight.startTime) },
          { header: 'Weight', numeric: true, cell: (weight) => `${weight.weight} kg` },
        ]}
      />
      <p className="text-small text-muted">Times are in {timeZone} time.</p>
    </div>
  )
}

interface SectionProps<Row> {
  id: string
  title: string
  empty: string
  columns: Column<Row>[]
  rows: Row[]
  rowKey: (row: Row) => string
}

function Section<Row>({ id, title, empty, columns, rows, rowKey }: SectionProps<Row>) {
  return (
    <Panel id={id} title={title}>
      {rows.length === 0 ? (
        <EmptyState message={empty} />
      ) : (
        <div className="mt-2 -mx-3">
          <Table labelledBy={id} columns={columns} rows={rows} rowKey={rowKey} />
        </div>
      )}
    </Panel>
  )
}
