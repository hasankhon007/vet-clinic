import { screen, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { Role } from './features/auth/api'
import { getToken, startSession } from './shared/api/session'
import { fakeApi, json, problem } from './test/fakeApi'
import { renderApp } from './test/renderApp'

const staffPages = ['Appointments', 'Owners', 'Pets', 'Services', 'Medications']
const navigation: [Role, string[]][] = [
  ['Administrator', ['Appointments', 'Owners', 'Pets', 'Employees', 'Services', 'Medications']],
  ['Veterinarian', staffPages],
  ['PetOwner', ['My profile', 'My pets', 'My appointments', 'My payments']],
]

function account(role: Role) {
  return json({ id: 'user-1', email: `${role}@vetclinic.local`, role, employeeId: null })
}

async function navigationLabels() {
  const nav = await screen.findByRole('navigation', { name: 'Main' })
  return within(nav)
    .getAllByRole('link')
    .map((link) => link.textContent)
}

async function submitSignIn(user: ReturnType<typeof renderApp>['user']) {
  await user.type(screen.getByLabelText('Email'), 'someone@vetclinic.local')
  await user.type(screen.getByLabelText('Password'), 'secret-password')
  await user.click(screen.getByRole('button', { name: 'Sign in' }))
}

describe('sign-in', () => {
  // AC-2
  it.each(navigation)('successful sign-in as %s opens the layout of that role', async (role, labels) => {
    const api = fakeApi({
      'POST /api/auth/login': () => json({ accessToken: 'token-1', expiresAt: '2030-01-01T00:00:00Z' }),
      'GET /api/auth/me': () => account(role),
    })
    const { user } = renderApp('/sign-in')

    await submitSignIn(user)

    expect(await navigationLabels()).toEqual(labels)
    expect(api.requests.find((r) => r.path === '/api/auth/login')?.body).toEqual({
      email: 'someone@vetclinic.local',
      password: 'secret-password',
    })
    expect(api.requests.find((r) => r.path === '/api/auth/me')?.authorization).toBe('Bearer token-1')
  })

  it('a 401 shows the message of the server and stays on sign-in', async () => {
    fakeApi({ 'POST /api/auth/login': () => problem(401, { detail: 'The email or password is incorrect.' }) })
    const { user } = renderApp('/sign-in')

    await submitSignIn(user)

    expect((await screen.findByRole('alert')).textContent).toBe('The email or password is incorrect.')
    expect(screen.getByRole('button', { name: 'Sign in' })).toBeDefined()
    expect(screen.queryByRole('navigation')).toBeNull()
    expect(getToken()).toBeNull()
  })

  it('validation errors of the server are shown next to their fields', async () => {
    fakeApi({
      'POST /api/auth/login': () =>
        problem(400, { errors: { email: ['Email is required.'], password: ['Password is required.'] } }),
    })
    const { user } = renderApp('/sign-in')

    await user.click(screen.getByRole('button', { name: 'Sign in' }))

    expect(await screen.findByText('Email is required.')).toBeDefined()
    expect(screen.getByLabelText('Email').getAttribute('aria-invalid')).toBe('true')
    expect(screen.getByRole('textbox', { name: 'Email', description: 'Email is required.' })).toBeDefined()
    expect(screen.getByText('Password is required.')).toBeDefined()
  })

  it('a server that cannot answer shows an error and the API as offline', async () => {
    fakeApi({
      'POST /api/auth/login': () => new Response('', { status: 500 }),
      'GET /api/health': () => new Response('Unhealthy', { status: 503 }),
    })
    const { user } = renderApp('/sign-in')

    await submitSignIn(user)

    expect((await screen.findByRole('alert')).textContent).toBe('The request failed (500). Try again.')
    expect(await screen.findByText('API status: offline')).toBeDefined()
  })

  it('the sign-in page shows the API as online', async () => {
    fakeApi({})
    renderApp('/sign-in')

    expect(await screen.findByText('API status: online')).toBeDefined()
  })
})

describe('protected routes', () => {
  it.each(['/', '/owners', '/no-such-page'])('%s without a token shows sign-in', async (path) => {
    const api = fakeApi({})
    renderApp(path)

    expect(await screen.findByRole('button', { name: 'Sign in' })).toBeDefined()
    expect(screen.queryByRole('navigation')).toBeNull()
    expect(api.requests.some((r) => r.path === '/api/auth/me')).toBe(false)
  })

  it('a token that the API refuses with 401 is dropped and sign-in is shown', async () => {
    fakeApi({ 'GET /api/auth/me': () => problem(401) })
    startSession('old-token')
    renderApp('/owners')

    expect(await screen.findByText('Your session has ended. Sign in again.')).toBeDefined()
    expect(screen.getByRole('button', { name: 'Sign in' })).toBeDefined()
    expect(getToken()).toBeNull()
  })

  it('a failure to load the account offers to try again', async () => {
    let available = false
    fakeApi({ 'GET /api/auth/me': () => (available ? account('Administrator') : problem(403, { detail: 'Refused.' })) })
    startSession('token-1')
    const { user } = renderApp()

    expect((await screen.findByRole('alert')).textContent).toBe('Refused.')
    available = true
    await user.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByRole('navigation', { name: 'Main' })).toBeDefined()
  })

  it('the menu button of small screens opens the menu, and Escape or a link closes it', async () => {
    fakeApi({ 'GET /api/auth/me': () => account('Administrator') })
    startSession('token-1')
    const { user } = renderApp()
    const menu = await screen.findByRole('button', { name: 'Menu' })
    const expanded = () => menu.getAttribute('aria-expanded')
    expect(expanded()).toBe('false')

    await user.click(menu)
    expect(expanded()).toBe('true')
    await user.keyboard('{Escape}')
    expect(expanded()).toBe('false')
    expect(document.activeElement).toBe(menu)

    await user.click(menu)
    await user.click(screen.getByRole('link', { name: 'Owners' }))
    expect(expanded()).toBe('false')
    expect(document.activeElement).toBe(menu)
  })

  it('a navigation link opens its page', async () => {
    fakeApi({ 'GET /api/auth/me': () => account('Administrator') })
    startSession('token-1')
    const { user } = renderApp()

    await user.click(await screen.findByRole('link', { name: 'Employees' }))

    expect(screen.getByRole('heading', { level: 1, name: 'Employees' })).toBeDefined()
  })

  it('a page of another role is not shown', async () => {
    fakeApi({ 'GET /api/auth/me': () => account('PetOwner') })
    startSession('token-1')
    renderApp('/employees')

    expect(await screen.findByRole('heading', { name: 'Page not found' })).toBeDefined()
    expect(screen.queryByRole('heading', { name: 'Employees' })).toBeNull()
  })

  it('sign-out returns to sign-in and forgets the data of the user', async () => {
    fakeApi({ 'GET /api/auth/me': () => account('Administrator') })
    startSession('token-1')
    const { user, queryClient } = renderApp()

    await user.click(await screen.findByRole('button', { name: 'Sign out' }))

    expect(await screen.findByRole('button', { name: 'Sign in' })).toBeDefined()
    expect(screen.queryByText('Your session has ended. Sign in again.')).toBeNull()
    expect(getToken()).toBeNull()
    expect(queryClient.getQueryData(['current-user'])).toBeUndefined()
  })
})
