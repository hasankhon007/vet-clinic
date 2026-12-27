import type { AppointmentStatus } from './api'

export const statusNames: Record<AppointmentStatus, string> = {
  Scheduled: 'Scheduled',
  CheckedIn: 'Checked in',
  InProgress: 'In progress',
  OnHold: 'On hold',
  Ready: 'Ready',
  Paid: 'Paid',
  Closed: 'Closed',
  Cancelled: 'Cancelled',
}
