import type { ReactNode } from 'react'
import { panelClass } from './styles'

interface PanelProps {
  id: string
  title: string
  /** Buttons or links beside the heading. */
  actions?: ReactNode
  children: ReactNode
}

/** A white area of the page with its heading, which also names it. */
export function Panel({ id, title, actions, children }: PanelProps) {
  return (
    <section aria-labelledby={id} className={`min-w-0 ${panelClass} p-panel`}>
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h2 id={id} className="text-section font-semibold">
          {title}
        </h2>
        {actions}
      </div>
      {children}
    </section>
  )
}
