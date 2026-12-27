import type { ReactNode } from 'react'

/** Named values of a record. The classes set the columns. */
export function Facts({ className = '', children }: { className?: string; children: ReactNode }) {
  return <dl className={`grid gap-x-6 gap-y-3 ${className}`}>{children}</dl>
}

export function Fact({ label, className = '', children }: { label: string; className?: string; children: ReactNode }) {
  return (
    <div className={`min-w-0 break-words ${className}`}>
      <dt className="text-small text-muted">{label}</dt>
      <dd className="font-medium">{children}</dd>
    </div>
  )
}
