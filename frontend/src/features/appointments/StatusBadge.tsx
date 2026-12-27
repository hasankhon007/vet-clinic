import type { AppointmentStatus } from './api'
import { statusNames } from './statusNames'

const colors: Record<AppointmentStatus, string> = {
  Scheduled: 'bg-status-scheduled-soft text-status-scheduled',
  CheckedIn: 'bg-status-checked-in-soft text-status-checked-in',
  InProgress: 'bg-status-in-progress-soft text-status-in-progress',
  OnHold: 'bg-status-on-hold-soft text-status-on-hold',
  Ready: 'bg-status-ready-soft text-status-ready',
  Paid: 'bg-status-paid-soft text-status-paid',
  Closed: 'bg-status-closed-soft text-status-closed',
  Cancelled: 'bg-status-cancelled-soft text-status-cancelled',
}

export function StatusBadge({ status }: { status: AppointmentStatus }) {
  return (
    <span className={`inline-block rounded-full px-2.5 text-small font-semibold whitespace-nowrap ${colors[status]}`}>
      {statusNames[status]}
    </span>
  )
}
