import { Link } from 'react-router'
import { formatDateTime } from '../../shared/clinicTime'
import { Button } from '../../shared/ui/Button'
import { useClinicTimeZone } from '../auth/api'
import type { AppointmentList } from './api'
import { statusNames } from './statusNames'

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
  const pageCount = Math.max(1, Math.ceil(list.totalCount / list.pageSize))

  if (list.totalCount === 0) {
    return <p className="mt-4 text-slate-600">{emptyMessage}</p>
  }

  return (
    <>
      <div className="mt-4 overflow-x-auto">
        <table className="w-full text-left">
          <caption className="text-left text-sm text-slate-600">Times are in {timeZone} time.</caption>
          <thead>
            <tr className="border-b border-slate-300">
              <th scope="col" className="py-2 pr-4">Start</th>
              <th scope="col" className="py-2 pr-4">Minutes</th>
              <th scope="col" className="py-2 pr-4">Pet</th>
              <th scope="col" className="py-2 pr-4">Veterinarian</th>
              <th scope="col" className="py-2">Status</th>
            </tr>
          </thead>
          <tbody>
            {list.items.map((appointment) => (
              <tr key={appointment.id} className="border-b border-slate-200">
                <td className="py-2 pr-4">
                  <Link to={`${basePath}/${appointment.id}`} className="text-teal-700 underline">
                    {formatDateTime(appointment.startTime, timeZone)}
                  </Link>
                </td>
                <td className="py-2 pr-4">{appointment.durationMinutes}</td>
                <td className="py-2 pr-4">{appointment.petName}</td>
                <td className="py-2 pr-4">{appointment.veterinarianName}</td>
                <td className="py-2">{statusNames[appointment.status]}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <nav aria-label="Pages" className="mt-4 flex flex-wrap items-center gap-4">
        <Button disabled={list.page <= 1} onClick={() => onPage(Math.min(list.page - 1, pageCount))}>
          Previous
        </Button>
        <span>
          Page {list.page} of {pageCount}, {list.totalCount} in total
        </span>
        <Button disabled={list.page >= pageCount} onClick={() => onPage(list.page + 1)}>
          Next
        </Button>
      </nav>
    </>
  )
}
