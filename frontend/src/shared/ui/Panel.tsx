import type { ReactNode } from 'react'

const panelClass = 'rounded-panel border border-line bg-surface p-panel'

/** A white area of the page with its heading, which also names it. */
export function Panel({ id, title, children }: { id: string; title: string; children: ReactNode }) {
  return (
    <section aria-labelledby={id} className={`min-w-0 ${panelClass}`}>
      <h2 id={id} className="text-section font-semibold">
        {title}
      </h2>
      {children}
    </section>
  )
}
