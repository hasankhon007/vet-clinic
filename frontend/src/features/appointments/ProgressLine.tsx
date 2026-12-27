import { Ban, Check, Pause } from 'lucide-react'
import type { AppointmentStatus } from './api'
import { statusNames } from './statusNames'

// The usual way of a visit, for display only. The server alone decides which status may follow.
const steps: AppointmentStatus[] = ['Scheduled', 'CheckedIn', 'InProgress', 'Ready', 'Paid', 'Closed']

/** Where the appointment is between Scheduled and Closed. */
export function ProgressLine({ status }: { status: AppointmentStatus }) {
  const cancelled = status === 'Cancelled'
  const onHold = status === 'OnHold'
  // An appointment on hold pauses the step "In progress". A cancelled one is on no step.
  const current = steps.indexOf(onHold ? 'InProgress' : status)

  return (
    <div className="@container rounded-panel border border-line bg-surface p-panel">
      {cancelled && (
        <p className="mb-3 flex items-center gap-2 font-semibold text-status-cancelled">
          <Ban aria-hidden="true" className="size-5" />
          This appointment is cancelled.
        </p>
      )}
      <ol aria-label="Progress" className="grid grid-cols-3 gap-x-1 gap-y-3 @xl:grid-cols-6">
        {steps.map((step, index) => {
          const done = index < current
          const isCurrent = index === current
          const paused = isCurrent && onHold
          return (
            <li
              key={step}
              aria-current={isCurrent ? 'step' : undefined}
              className={`flex items-center gap-1 border-t-4 pt-1.5 text-small ${
                paused
                  ? 'border-status-on-hold font-semibold text-status-on-hold'
                  : isCurrent
                    ? 'border-accent font-semibold text-accent-strong'
                    : done
                      ? 'border-accent text-ink'
                      : 'border-line text-muted'
              } ${cancelled ? 'line-through' : ''}`}
            >
              {done && <Check aria-hidden="true" className="size-4 shrink-0 text-accent" />}
              {paused && <Pause aria-hidden="true" className="size-4 shrink-0" />}
              <span>{paused ? statusNames.OnHold : statusNames[step]}</span>
              {done && <span className="sr-only">(done)</span>}
            </li>
          )
        })}
      </ol>
    </div>
  )
}
