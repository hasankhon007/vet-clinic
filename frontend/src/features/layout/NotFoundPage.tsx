import { SearchX } from 'lucide-react'
import { Link } from 'react-router'
import { buttonClass, panelClass } from '../../shared/ui/styles'

export function NotFoundPage() {
  return (
    <div className={`mx-auto flex max-w-md flex-col items-center gap-3 px-panel py-10 text-center ${panelClass}`}>
      <SearchX aria-hidden="true" className="size-10 text-muted" />
      <h1 className="text-title font-semibold">Page not found</h1>
      <p className="text-muted">There is no such page, or your account may not open it.</p>
      <Link to="/" className={buttonClass('secondary')}>
        Go to the home page
      </Link>
    </div>
  )
}
