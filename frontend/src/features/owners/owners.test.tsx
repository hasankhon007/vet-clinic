import { screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it } from 'vitest'
import { startSession } from '../../shared/api/session'
import { fakeApi, json, problem } from '../../test/fakeApi'
import { renderApp } from '../../test/renderApp'
import type { Owner } from './api'

const ann: Owner = {
  id: 'owner-1',
  fullName: 'Ann Lee',
  phone: '+998901234567',
  email: 'ann@example.com',
  loginEmail: null,
  isDeleted: false,
}

type Routes = Parameters<typeof fakeApi>[0]

function signedInAs(role: string, routes: Routes = {}) {
  return fakeApi({
    'GET /api/auth/me': () => json({ id: 'user-1', email: 'me@vetclinic.local', role, employeeId: 'employee-9' }),
    // The page of an owner also lists their pets.
    'GET /api/pets?ownerId=owner-1': () => json([]),
    ...routes,
  })
}

async function search(user: ReturnType<typeof renderApp>['user'], text: string) {
  const box = await screen.findByRole('searchbox')
  await user.clear(box)
  if (text) {
    await user.type(box, text)
  }
  await user.click(screen.getByRole('button', { name: 'Search' }))
}

beforeEach(() => startSession('token-1'))

describe('owner search', () => {
  it('shows all owners, then those that match the searched text', async () => {
    const other: Owner = { ...ann, id: 'owner-2', fullName: 'Bob Ray', phone: '+998907654321' }
    const api = signedInAs('Administrator', {
      'GET /api/owners': () => json([ann, other]),
      'GET /api/owners?search=%2B998%2090%20123-45-67': () => json([ann]),
    })
    const { user } = renderApp('/owners')
    await screen.findByRole('row', { name: /Bob Ray/ })

    await search(user, '+998 90 123-45-67')

    expect(await screen.findByRole('row', { name: /Ann Lee/ })).toBeDefined()
    expect(screen.queryByRole('row', { name: /Bob Ray/ })).toBeNull()
    expect(api.requests.at(-1)?.path).toBe('/api/owners?search=%2B998%2090%20123-45-67')
  })

  // User flow 1
  it('says that a phone has no match, and creates the owner', async () => {
    const api = signedInAs('Administrator', {
      'GET /api/owners': () => json([]),
      'GET /api/owners?search=%2B998901234567': () => json([]),
      'POST /api/owners': () => json(ann),
      'GET /api/owners/owner-1': () => json(ann),
    })
    const { user } = renderApp('/owners')

    await search(user, '+998901234567')
    expect(await screen.findByText('No owners match “+998901234567”.')).toBeDefined()
    await user.click(screen.getByRole('link', { name: 'New owner' }))
    await user.type(await screen.findByLabelText('Full name'), 'Ann Lee')
    await user.type(screen.getByLabelText('Phone (with + and country code)'), '+998 90 123 45 67')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('heading', { name: 'Ann Lee' })).toBeDefined()
    expect(screen.getByText('+998901234567')).toBeDefined()
    expect(api.requests.find((r) => r.method === 'POST')?.body).toEqual({
      fullName: 'Ann Lee',
      phone: '+998 90 123 45 67',
      email: null,
    })
  })

  it('says when there are no owners', async () => {
    signedInAs('Administrator', { 'GET /api/owners': () => json([]) })
    renderApp('/owners')

    expect(await screen.findByText('There are no owners yet.')).toBeDefined()
  })

  it('shows the message of a failure and can try again', async () => {
    let allowed = false
    signedInAs('Administrator', {
      'GET /api/owners': () => (allowed ? json([ann]) : problem(403, { detail: 'Refused.' })),
    })
    const { user } = renderApp('/owners')

    expect((await screen.findByRole('alert')).textContent).toBe('Refused.')
    allowed = true
    await user.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByRole('row', { name: /Ann Lee/ })).toBeDefined()
  })
})

describe('owner pages for a veterinarian', () => {
  it('shows the list and the detail without any way to change them', async () => {
    signedInAs('Veterinarian', {
      'GET /api/owners': () => json([ann]),
      'GET /api/owners/owner-1': () => json(ann),
    })
    const { user } = renderApp('/owners')

    const link = await screen.findByRole('link', { name: 'Ann Lee' })
    expect(screen.queryByRole('link', { name: 'New owner' })).toBeNull()
    await user.click(link)

    expect(await screen.findByRole('heading', { name: 'Ann Lee' })).toBeDefined()
    expect(screen.getByText('No login')).toBeDefined()
    expect(screen.queryByRole('link', { name: 'Edit' })).toBeNull()
    expect(screen.queryByRole('form', { name: 'Create login' })).toBeNull()
  })

  it.each(['/owners/new', '/owners/owner-1/edit'])('%s is not shown', async (path) => {
    const api = signedInAs('Veterinarian')
    renderApp(path)

    expect(await screen.findByRole('heading', { name: 'Page not found' })).toBeDefined()
    expect(api.requests.some((r) => r.path.startsWith('/api/owners'))).toBe(false)
  })
})

describe('owner form', () => {
  it('shows validation errors of the server next to their fields', async () => {
    signedInAs('Administrator', {
      'POST /api/owners': () =>
        problem(400, { errors: { phone: ['Phone is required.'], email: ['Enter a valid email address.'] } }),
    })
    const { user } = renderApp('/owners/new')

    await user.type(await screen.findByLabelText('Full name'), 'Ann Lee')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(
      await screen.findByRole('textbox', {
        name: 'Phone (with + and country code)',
        description: 'Phone is required.',
      }),
    ).toBeDefined()
    expect(screen.getByText('Enter a valid email address.')).toBeDefined()
    expect(screen.getByLabelText<HTMLInputElement>('Full name').value).toBe('Ann Lee')
    expect(screen.queryByRole('alert')).toBeNull()
  })

  it('shows that the phone belongs to another owner', async () => {
    signedInAs('Administrator', {
      'POST /api/owners': () => problem(409, { detail: 'This phone number belongs to another owner.' }),
    })
    const { user } = renderApp('/owners/new')

    await user.click(await screen.findByRole('button', { name: 'Save' }))

    expect((await screen.findByRole('alert')).textContent).toBe('This phone number belongs to another owner.')
  })

  it('is filled with the owner and shows the changed values after saving', async () => {
    let stored = ann
    const api = signedInAs('Administrator', {
      'GET /api/owners/owner-1': () => json(stored),
      'PUT /api/owners/owner-1': () => {
        stored = { ...ann, fullName: 'Ann Park' }
        return json(stored)
      },
    })
    const { user } = renderApp('/owners/owner-1')

    await user.click(await screen.findByRole('link', { name: 'Edit' }))
    const name = await screen.findByLabelText<HTMLInputElement>('Full name')
    expect(name.value).toBe('Ann Lee')
    expect(screen.getByLabelText<HTMLInputElement>('Phone (with + and country code)').value).toBe('+998901234567')
    await user.clear(name)
    await user.type(name, 'Ann Park')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('heading', { name: 'Ann Park' })).toBeDefined()
    expect(api.requests.find((r) => r.method === 'PUT')?.body).toEqual({
      fullName: 'Ann Park',
      phone: '+998901234567',
      email: 'ann@example.com',
    })
  })
})

describe('create-login form', () => {
  async function submitLogin(user: ReturnType<typeof renderApp>['user']) {
    const form = await screen.findByRole('form', { name: 'Create login' })
    await user.type(within(form).getByLabelText('Login email'), 'ann.login@example.com')
    await user.type(within(form).getByLabelText('Initial password'), 'first-password')
    await user.click(within(form).getByRole('button', { name: 'Create login' }))
  }

  it('creates the login, after which the form is gone', async () => {
    let stored = ann
    const api = signedInAs('Administrator', {
      'GET /api/owners/owner-1': () => json(stored),
      'POST /api/owners/owner-1/login': () => {
        stored = { ...ann, loginEmail: 'ann.login@example.com' }
        return json(stored)
      },
    })
    const { user } = renderApp('/owners/owner-1')

    await submitLogin(user)

    expect(await screen.findByText('ann.login@example.com')).toBeDefined()
    expect(screen.queryByRole('form', { name: 'Create login' })).toBeNull()
    expect(api.requests.find((r) => r.method === 'POST')?.body).toEqual({
      email: 'ann.login@example.com',
      password: 'first-password',
    })
  })

  it('shows that the email is already used', async () => {
    signedInAs('Administrator', {
      'GET /api/owners/owner-1': () => json(ann),
      'POST /api/owners/owner-1/login': () =>
        problem(409, { detail: 'This email is already used by another account.' }),
    })
    const { user } = renderApp('/owners/owner-1')

    await submitLogin(user)

    expect((await screen.findByRole('alert')).textContent).toBe('This email is already used by another account.')
    expect(screen.getByLabelText<HTMLInputElement>('Login email').value).toBe('ann.login@example.com')
  })

  it('is not offered for an owner who has a login', async () => {
    signedInAs('Administrator', {
      'GET /api/owners/owner-1': () => json({ ...ann, loginEmail: 'ann.login@example.com' }),
    })
    renderApp('/owners/owner-1')

    expect(await screen.findByText('ann.login@example.com')).toBeDefined()
    expect(screen.queryByRole('form', { name: 'Create login' })).toBeNull()
  })
})

describe('owner deletion', () => {
  // BR-16
  it('deletes the owner only after a confirmation, and then shows them as deleted', async () => {
    let stored = ann
    const api = signedInAs('Administrator', {
      'GET /api/owners/owner-1': () => json(stored),
      'DELETE /api/owners/owner-1': () => {
        stored = { ...ann, isDeleted: true }
        return new Response(null, { status: 204 })
      },
    })
    const { user } = renderApp('/owners/owner-1')
    const deletions = () => api.requests.filter((r) => r.method === 'DELETE')

    await user.click(await screen.findByRole('button', { name: 'Delete owner' }))
    const dialog = within(screen.getByRole('dialog', { name: 'Delete owner' }))
    expect(dialog.getByText(/^Ann Lee and all their pets .* This cannot be undone\.$/)).toBeDefined()
    await user.click(dialog.getByRole('button', { name: 'Back' }))
    expect(screen.queryByRole('dialog')).toBeNull()
    expect(deletions()).toHaveLength(0)

    await user.click(screen.getByRole('button', { name: 'Delete owner' }))
    await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Delete owner' }))

    expect(await screen.findByText('This owner and their pets are deleted.')).toBeDefined()
    expect(deletions()).toHaveLength(1)
    expect(screen.getByRole('heading', { name: 'Ann Lee' })).toBeDefined()
    expect(screen.queryByRole('dialog')).toBeNull()
    expect(screen.queryByRole('button', { name: 'Delete owner' })).toBeNull()
    expect(screen.queryByRole('link', { name: 'Edit' })).toBeNull()
    expect(screen.queryByRole('link', { name: 'Add pet' })).toBeNull()
    expect(screen.queryByRole('form', { name: 'Create login' })).toBeNull()
  })

  // BR-16
  it('shows why the owner cannot be deleted and keeps them', async () => {
    const refused = 'The owner has a pet with an appointment that is not closed or cancelled, and cannot be deleted.'
    signedInAs('Administrator', {
      'GET /api/owners/owner-1': () => json(ann),
      'DELETE /api/owners/owner-1': () => problem(409, { detail: refused }),
    })
    const { user } = renderApp('/owners/owner-1')

    await user.click(await screen.findByRole('button', { name: 'Delete owner' }))
    const dialog = within(screen.getByRole('dialog'))
    await user.click(dialog.getByRole('button', { name: 'Delete owner' }))

    expect((await dialog.findByRole('alert')).textContent).toBe(refused)
    await user.click(dialog.getByRole('button', { name: 'Back' }))
    expect(screen.getByRole('link', { name: 'Edit' })).toBeDefined()
    expect(screen.queryByText('This owner and their pets are deleted.')).toBeNull()

    // The message belongs to the last attempt.
    await user.click(screen.getByRole('button', { name: 'Delete owner' }))
    expect(within(screen.getByRole('dialog')).queryByRole('alert')).toBeNull()
  })

  // BR-18
  it('is not offered to a veterinarian', async () => {
    signedInAs('Veterinarian', { 'GET /api/owners/owner-1': () => json(ann) })
    renderApp('/owners/owner-1')

    expect(await screen.findByRole('heading', { name: 'Ann Lee' })).toBeDefined()
    expect(screen.queryByRole('button', { name: 'Delete owner' })).toBeNull()
  })
})
