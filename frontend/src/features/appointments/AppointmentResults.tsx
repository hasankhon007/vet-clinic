import { Link } from 'react-router'
import { formatDateTime } from '../../shared/clinicTime'
import { EmptyState } from '../../shared/ui/EmptyState'
import { Pagination } from '../../shared/ui/Pagination'
import { linkClass } from '../../shared/ui/styles'
import { Table } from '../../shared/ui/Table'
import { useClinicTimeZone } from '../auth/api'
import type { AppointmentList } from './api'
import { StatusBadge } from './StatusBadge'

interface AppointmentResultsProps {
  list: AppointmentList
  emptyMessage: string
  /** Where the pages of the single appointments are. */
  basePath: string
  onPage: (page: number) => void
}

/** One page of appointments as a table, with the buttons to the other pages. */
export function AppointmentResults({ list, emptyMessage, basePath, onPage }: AppointmentResultsProps) {
  const timeZone = useClinicTimeZone()
  const panel = 'mt-4 rounded-panel border border-line bg-surface'

  if (list.totalCount === 0) {
    return (
      <div className={`${panel} px-panel`}>
        <EmptyState message={emptyMessage} />
      </div>
    )
  }

  return (
    <div className="flex flex-col gap-4">
      <div className={panel}>
        <Table
          className="appointment-rows"
          caption={`Times are in ${timeZone} time.`}
          rows={list.items}
          rowKey={(appointment) => appointment.id}
          columns={[
            {
              header: 'Start',
              cell: (appointment) => (
                <Link to={`${basePath}/${appointment.id}`} className={`${linkClass} whitespace-nowrap`}>
                  {formatDateTime(appointment.startTime, timeZone)}
                </Link>
              ),
            },
            { header: 'Minutes', cell: (appointment) => appointment.durationMinutes },
            { header: 'Pet', cell: (appointment) => <span className="font-medium">{appointment.petName}</span> },
            { header: 'Veterinarian', cell: (appointment) => appointment.veterinarianName },
            { header: 'Status', cell: (appointment) => <StatusBadge status={appointment.status} /> },
          ]}
        />
      </div>
      <Pagination page={list.page} pageSize={list.pageSize} totalCount={list.totalCount} onPage={onPage} />
    </div>
  )
}
