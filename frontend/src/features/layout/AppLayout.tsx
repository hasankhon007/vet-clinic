import {
  CalendarDays,
  CreditCard,
  IdCard,
  LogOut,
  Menu,
  PawPrint,
  Pill,
  Stethoscope,
  UserRound,
  Users,
  X,
  type LucideIcon,
} from 'lucide-react'
import { useRef, useState } from 'react'
import { NavLink, Outlet } from 'react-router'
import { endSession } from '../../shared/api/session'
import { Button } from '../../shared/ui/Button'
import type { CurrentUser } from '../auth/api'
import { pages } from './pages'
import { roleNames } from './roleNames'

const icons: Record<string, LucideIcon> = {
  '/appointments': CalendarDays,
  '/owners': Users,
  '/pets': PawPrint,
  '/employees': IdCard,
  '/services': Stethoscope,
  '/medications': Pill,
  '/my/profile': UserRound,
  '/my/pets': PawPrint,
  '/my/appointments': CalendarDays,
  '/my/payments': CreditCard,
}

export function AppLayout({ user }: { user: CurrentUser }) {
  // Only small screens have a menu button. Wider ones always show the sidebar.
  const [menuOpen, setMenuOpen] = useState(false)
  const menuButton = useRef<HTMLButtonElement>(null)

  return (
    <div className="min-h-screen md:flex">
      <header
        className="flex flex-col border-b border-line bg-surface md:sticky md:top-0 md:h-screen md:w-60 md:shrink-0 md:border-r md:border-b-0"
        onKeyDown={(event) => {
          if (event.key === 'Escape' && menuOpen) {
            setMenuOpen(false)
            menuButton.current?.focus()
          }
        }}
      >
        <div className="flex items-center justify-between gap-3 px-4 py-3 md:py-5">
          <span className="flex items-center gap-2 text-section font-semibold">
            <PawPrint aria-hidden="true" className="size-6 text-accent" />
            Veterinary Clinic
          </span>
          <button
            ref={menuButton}
            type="button"
            aria-expanded={menuOpen}
            aria-controls="app-menu"
            onClick={() => setMenuOpen((open) => !open)}
            className="inline-flex min-h-10 items-center gap-2 rounded-control border border-control px-3 font-medium md:hidden"
          >
            {menuOpen ? <X aria-hidden="true" className="size-5" /> : <Menu aria-hidden="true" className="size-5" />}
            Menu
          </button>
        </div>

        <div id="app-menu" className={`${menuOpen ? 'flex' : 'hidden'} min-h-0 flex-1 flex-col md:flex`}>
          <nav aria-label="Main" className="flex-1 overflow-y-auto px-2 py-2">
            <ul className="flex flex-col gap-1">
              {pages
                .filter((page) => page.roles.includes(user.role))
                .map((page) => {
                  const Icon = icons[page.path]
                  return (
                    <li key={page.path}>
                      <NavLink
                        to={page.path}
                        onClick={() => {
                          // The link is hidden with the menu, so the focus goes back to the button that opened it.
                          if (menuOpen) {
                            menuButton.current?.focus()
                          }
                          setMenuOpen(false)
                        }}
                        className="flex min-h-10 items-center gap-3 rounded-control px-3 text-muted hover:bg-canvas hover:text-ink aria-[current=page]:bg-accent-soft aria-[current=page]:font-semibold aria-[current=page]:text-accent-strong"
                      >
                        <Icon aria-hidden="true" className="size-5 shrink-0" />
                        {page.title}
                      </NavLink>
                    </li>
                  )
                })}
            </ul>
          </nav>

          <div className="flex flex-col gap-3 border-t border-line px-4 py-4">
            <p className="text-small break-words">
              <span className="block font-medium">{user.email}</span>
              <span className="block text-muted">{roleNames[user.role]}</span>
            </p>
            <Button variant="secondary" onClick={endSession}>
              <LogOut aria-hidden="true" className="size-4" />
              Sign out
            </Button>
          </div>
        </div>
      </header>

      <main className="min-w-0 flex-1 px-4 py-section md:px-page">
        <div className="mx-auto max-w-6xl">
          <Outlet />
        </div>
      </main>
    </div>
  )
}
