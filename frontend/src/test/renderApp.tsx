import { QueryClientProvider } from '@tanstack/react-query'
import { render } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import App from '../App'
import { createQueryClient } from '../shared/queryClient'

/** Renders the whole application at a path, with an empty query cache. */
export function renderApp(path = '/') {
  const queryClient = createQueryClient()
  const user = userEvent.setup()

  render(
    <QueryClientProvider client={queryClient}>
      <MemoryRouter initialEntries={[path]}>
        <App />
      </MemoryRouter>
    </QueryClientProvider>,
  )

  return { user, queryClient }
}
