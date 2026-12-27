import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { formatDateTime } from '../../shared/clinicTime'
import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { LoadingState } from '../../shared/ui/LoadingState'
import { statusNames } from '../appointments/statusNames'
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
    <div className="mt-8 flex flex-col items-start gap-2">
      <ErrorMessage message={history.error.message} />
      <Button onClick={() => void history.refetch()}>Try again</Button>
    </div>
  ) : (
    <LoadingState />
  )
}

function Sections({ history, appointmentsPath }: { history: History; appointmentsPath: string }) {
  const timeZone = useClinicTimeZone()
  const appointmentLink = (id: string, startTime: string) => (
    <Link key="start" to={`${appointmentsPath}/${id}`} className="text-teal-700 underline">
      {formatDateTime(startTime, timeZone)}
    </Link>
  )

  return (
    <>
      <Section
        id="pet-appointments"
        title="Appointments"
        empty="This pet has no appointments yet."
        columns={['Start', 'Veterinarian', 'Status', 'Diagnosis']}
        rows={history.appointments.map((appointment) => ({
          key: appointment.id,
          cells: [
            appointmentLink(appointment.id, appointment.startTime),
            appointment.veterinarianName,
            statusNames[appointment.status],
            <span key="diagnosis" className="whitespace-pre-wrap">{appointment.diagnosis}</span>,
          ],
        }))}
      />
      <Section
        id="pet-weights"
        title="Weight history"
        empty="No weight has been recorded."
        columns={['Appointment', 'Weight']}
        rows={history.weights.map((weight) => ({
          key: weight.appointmentId,
          cells: [appointmentLink(weight.appointmentId, weight.startTime), `${weight.weight} kg`],
        }))}
      />
      <Section
        id="pet-vaccinations"
        title="Vaccinations"
        empty="No vaccinations have been recorded."
        columns={['Appointment', 'Vaccination', 'Quantity']}
        rows={history.vaccinations.map((vaccination) => ({
          key: vaccination.lineItemId,
          cells: [
            appointmentLink(vaccination.appointmentId, vaccination.startTime),
            vaccination.name,
            vaccination.quantity,
          ],
        }))}
      />
      <p className="mt-2 text-sm text-slate-600">Times are in {timeZone} time.</p>
    </>
  )
}

interface SectionProps {
  id: string
  title: string
  empty: string
  columns: string[]
  rows: { key: string; cells: ReactNode[] }[]
}

function Section({ id, title, empty, columns, rows }: SectionProps) {
  return (
    <section aria-labelledby={id} className="mt-8">
      <h2 id={id} className="text-xl font-semibold">{title}</h2>
      {rows.length === 0 ? (
        <p className="mt-4 text-slate-600">{empty}</p>
      ) : (
        <div className="mt-4 overflow-x-auto">
          <table className="w-full text-left" aria-labelledby={id}>
            <thead>
              <tr className="border-b border-slate-300">
                {columns.map((column) => (
                  <th key={column} scope="col" className="py-2 pr-4">{column}</th>
                ))}
              </tr>
            </thead>
            <tbody>
              {rows.map((row) => (
                <tr key={row.key} className="border-b border-slate-200 align-top">
                  {row.cells.map((cell, index) => (
                    <td key={columns[index]} className="py-2 pr-4">{cell}</td>
                  ))}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  )
}
