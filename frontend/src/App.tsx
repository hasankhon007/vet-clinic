import { useQueryClient } from '@tanstack/react-query'
import { useEffect } from 'react'
import { Route, Routes } from 'react-router'
import { RequireRole } from './features/auth/RequireRole'
import { RequireSession } from './features/auth/RequireSession'
import { SignInPage } from './features/auth/SignInPage'
import { HomePage } from './features/layout/HomePage'
import { NotFoundPage } from './features/layout/NotFoundPage'
import { pages } from './features/layout/pages'
import { PlaceholderPage } from './features/layout/PlaceholderPage'
import { getToken, subscribeToSession } from './shared/api/session'

export default function App() {
  const queryClient = useQueryClient()

  // Data loaded for one user must not be shown to the next one.
  useEffect(
    () =>
      subscribeToSession(() => {
        if (!getToken()) {
          queryClient.clear()
        }
      }),
    [queryClient],
  )

  return (
    <Routes>
      <Route path="/sign-in" element={<SignInPage />} />
      <Route element={<RequireSession />}>
        <Route index element={<HomePage />} />
        {pages.map((page) => (
          <Route
            key={page.path}
            path={page.path}
            element={
              <RequireRole roles={page.roles}>
                <PlaceholderPage title={page.title} />
              </RequireRole>
            }
          />
        ))}
        <Route path="*" element={<NotFoundPage />} />
      </Route>
    </Routes>
  )
}
