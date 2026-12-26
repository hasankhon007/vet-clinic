import { NavLink, Outlet } from 'react-router'
import { endSession } from '../../shared/api/session'
import { Button } from '../../shared/ui/Button'
import type { CurrentUser } from '../auth/api'
import { pages } from './pages'
import { roleNames } from './roleNames'

export function AppLayout({ user }: { user: CurrentUser }) {
  return (
    <div className="min-h-screen text-slate-900">
      <header className="flex flex-wrap items-center justify-between gap-4 border-b border-slate-200 px-6 py-3">
        <span className="text-lg font-semibold">Veterinary Clinic</span>
        <div className="flex items-center gap-4">
          <span className="text-sm text-slate-600">
            {user.email} ({roleNames[user.role]})
          </span>
          <Button onClick={endSession}>Sign out</Button>
        </div>
      </header>

      <nav aria-label="Main" className="border-b border-slate-200 px-6">
        <ul className="flex flex-wrap gap-4">
          {pages
            .filter((page) => page.roles.includes(user.role))
            .map((page) => (
              <li key={page.path}>
                <NavLink
                  to={page.path}
                  className="block border-b-2 border-transparent py-2 aria-[current=page]:border-teal-700 aria-[current=page]:font-medium"
                >
                  {page.title}
                </NavLink>
              </li>
            ))}
        </ul>
      </nav>

      <main className="px-6 py-6">
        <Outlet />
      </main>
    </div>
  )
}
