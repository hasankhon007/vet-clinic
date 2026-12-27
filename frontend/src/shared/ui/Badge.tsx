import type { ReactNode } from 'react'

/** A short state in a coloured pill. The colours are given by the caller. */
export function Badge({ className, children }: { className: string; children: ReactNode }) {
  return (
    <span className={`inline-block rounded-full px-2.5 text-small font-semibold whitespace-nowrap ${className}`}>
      {children}
    </span>
  )
}
