import { screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it } from 'vitest'
import { startSession } from '../../shared/api/session'
import { fakeApi, json, problem } from '../../test/fakeApi'
import { renderApp } from '../../test/renderApp'
import type { Employee } from './api'

const vet: Employee = {
  id: 'employee-1',
  fullName: 'Vera Smith',
  role: 'Veterinarian',
  specialization: 'Surgery',
  email: 'vera@vetclinic.local',
  isActive: true,
}
const former: Employee = {
  id: 'employee-2',
  fullName: 'Adam Gray',
  role: 'Administrator',
  specialization: null,
  email: 'adam@vetclinic.local',
  isActive: false,
}

type Routes = Parameters<typeof fakeApi>[0]

function signedInAs(role: string, routes: Routes = {}) {
  return fakeApi({
    'GET /api/auth/me': () => json({ id: 'user-1', email: 'me@vetclinic.local', role, employeeId: 'employee-9' }),
    ...routes,
  })
}

async function fillNewEmployee(user: ReturnType<typeof renderApp>['user']) {
  await user.type(await screen.findByLabelText('Full name'), 'Vera Smith')
  await user.type(screen.getByLabelText('Specialization (optional)'), 'Surgery')
  await user.type(screen.getByLabelText('Email'), 'vera@vetclinic.local')
  await user.type(screen.getByLabelText('Initial password'), 'first-password')
}

beforeEach(() => startSession('token-1'))

describe('employee list', () => {
  it('shows each employee and who is active', async () => {
    signedInAs('Administrator', { 'GET /api/employees': () => json([former, vet]) })
    renderApp('/employees')

    const active = await screen.findByRole('row', { name: /Vera Smith/ })
    expect(within(active).getByText('Active')).toBeDefined()
    expect(within(active).getByText('Surgery')).toBeDefined()
    const inactive = screen.getByRole('row', { name: /Adam Gray/ })
    expect(within(inactive).getByText('Deactivated')).toBeDefined()
  })

  it('says when there are no employees', async () => {
    signedInAs('Administrator', { 'GET /api/employees': () => json([]) })
    renderApp('/employees')

    expect(await screen.findByText('There are no employees yet.')).toBeDefined()
  })

  it('shows the message of a refusal', async () => {
    signedInAs('Administrator', { 'GET /api/employees': () => problem(403, { detail: 'Refused.' }) })
    renderApp('/employees')

    expect((await screen.findByRole('alert')).textContent).toBe('Refused.')
  })

  it.each(['/employees', '/employees/new', '/employees/employee-1'])(
    '%s is not shown to a veterinarian',
    async (path) => {
      const api = signedInAs('Veterinarian')
      renderApp(path)

      expect(await screen.findByRole('heading', { name: 'Page not found' })).toBeDefined()
      expect(api.requests.some((r) => r.path.startsWith('/api/employees'))).toBe(false)
    },
  )
})

// BR-20
describe('employee deactivation', () => {
  it('asks for confirmation and sends nothing when the administrator goes back', async () => {
    const api = signedInAs('Administrator', { 'GET /api/employees': () => json([former, vet]) })
    const { user } = renderApp('/employees')

    await user.click(await screen.findByRole('button', { name: 'Deactivate Vera Smith' }))
    const dialog = screen.getByRole('dialog', { name: 'Deactivate employee' })
    expect(within(dialog).getByText(/Vera Smith will no longer be able to sign in/)).toBeDefined()
    await user.click(within(dialog).getByRole('button', { name: 'Back' }))

    expect(screen.queryByRole('dialog')).toBeNull()
    expect(api.requests.some((r) => r.method === 'POST')).toBe(false)
    expect(screen.queryByRole('button', { name: 'Deactivate Adam Gray' })).toBeNull()
  })

  it('deactivates after the confirmation and shows the employee as deactivated', async () => {
    let stored = vet
    const api = signedInAs('Administrator', {
      'GET /api/employees': () => json([stored]),
      'POST /api/employees/employee-1/deactivate': () => {
        stored = { ...vet, isActive: false }
        return json(stored)
      },
    })
    const { user } = renderApp('/employees')

    await user.click(await screen.findByRole('button', { name: 'Deactivate Vera Smith' }))
    await user.click(screen.getByRole('button', { name: 'Deactivate employee' }))

    expect(await screen.findByRole('cell', { name: 'Deactivated' })).toBeDefined()
    expect(screen.queryByRole('dialog')).toBeNull()
    expect(screen.queryByRole('button', { name: 'Deactivate Vera Smith' })).toBeNull()
    expect(api.requests.filter((r) => r.method === 'POST')).toHaveLength(1)
  })

  it('shows why the server refused and keeps the employee active', async () => {
    const detail = 'The veterinarian has an appointment that is not closed or cancelled, and cannot be deactivated.'
    signedInAs('Administrator', {
      'GET /api/employees': () => json([vet]),
      'POST /api/employees/employee-1/deactivate': () => problem(409, { detail }),
    })
    const { user } = renderApp('/employees')

    await user.click(await screen.findByRole('button', { name: 'Deactivate Vera Smith' }))
    await user.click(screen.getByRole('button', { name: 'Deactivate employee' }))

    const dialog = screen.getByRole('dialog', { name: 'Deactivate employee' })
    expect((await within(dialog).findByRole('alert')).textContent).toBe(detail)
    expect(screen.getByRole('cell', { name: 'Active', hidden: true })).toBeDefined()
  })
})

describe('employee form', () => {
  it('creates a veterinarian, who then appears in the list', async () => {
    const stored: Employee[] = []
    const api = signedInAs('Administrator', {
      'GET /api/employees': () => json(stored),
      'POST /api/employees': () => {
        stored.push(vet)
        return json(vet)
      },
    })
    const { user } = renderApp('/employees')

    await user.click(await screen.findByRole('link', { name: 'New employee' }))
    await fillNewEmployee(user)
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('row', { name: /Vera Smith/ })).toBeDefined()
    expect(api.requests.find((r) => r.method === 'POST')?.body).toEqual({
      fullName: 'Vera Smith',
      role: 'Veterinarian',
      specialization: 'Surgery',
      email: 'vera@vetclinic.local',
      password: 'first-password',
    })
  })

  it('shows validation errors of the server next to their fields', async () => {
    signedInAs('Administrator', {
      'POST /api/employees': () =>
        problem(400, {
          errors: {
            email: ['Enter a valid email address.'],
            password: ['Password must have at least 8 characters.'],
          },
        }),
    })
    const { user } = renderApp('/employees/new')

    await fillNewEmployee(user)
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(
      await screen.findByRole('textbox', { name: 'Email', description: 'Enter a valid email address.' }),
    ).toBeDefined()
    expect(screen.getByText('Password must have at least 8 characters.')).toBeDefined()
    expect(screen.getByLabelText<HTMLInputElement>('Full name').value).toBe('Vera Smith')
    expect(screen.queryByRole('alert')).toBeNull()
  })

  it('shows that the email is already used', async () => {
    signedInAs('Administrator', {
      'POST /api/employees': () => problem(409, { detail: 'This email is already used by another account.' }),
    })
    const { user } = renderApp('/employees/new')

    await fillNewEmployee(user)
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect((await screen.findByRole('alert')).textContent).toBe('This email is already used by another account.')
  })

  it('offers no specialization for an administrator and sends none', async () => {
    const api = signedInAs('Administrator', { 'POST /api/employees': () => json(former) })
    const { user } = renderApp('/employees/new')

    await fillNewEmployee(user)
    await user.selectOptions(screen.getByLabelText('Role'), 'Administrator')

    expect(screen.queryByLabelText('Specialization (optional)')).toBeNull()
    await user.click(screen.getByRole('button', { name: 'Save' }))
    await screen.findByRole('heading', { name: 'Employees' })
    expect(api.requests.find((r) => r.method === 'POST')?.body).toMatchObject({
      role: 'Administrator',
      specialization: null,
    })
  })

  it('edits only the name and specialization of an employee', async () => {
    let stored = vet
    const api = signedInAs('Administrator', {
      'GET /api/employees': () => json([stored]),
      'GET /api/employees/employee-1': () => json(stored),
      'PUT /api/employees/employee-1': () => {
        stored = { ...vet, fullName: 'Vera Jones' }
        return json(stored)
      },
    })
    const { user } = renderApp('/employees')

    await user.click(await screen.findByRole('link', { name: 'Edit Vera Smith' }))
    const name = await screen.findByLabelText<HTMLInputElement>('Full name')
    expect(name.value).toBe('Vera Smith')
    expect(screen.queryByLabelText('Email')).toBeNull()
    expect(screen.queryByLabelText('Role')).toBeNull()
    expect(screen.queryByLabelText('Initial password')).toBeNull()
    expect(screen.getByText('vera@vetclinic.local')).toBeDefined()

    await user.clear(name)
    await user.type(name, 'Vera Jones')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('row', { name: /Vera Jones/ })).toBeDefined()
    expect(api.requests.find((r) => r.method === 'PUT')?.body).toEqual({
      fullName: 'Vera Jones',
      specialization: 'Surgery',
    })
  })

  it('shows that the employee does not exist', async () => {
    signedInAs('Administrator', {
      'GET /api/employees/missing': () => problem(404, { detail: 'The employee does not exist.' }),
    })
    renderApp('/employees/missing')

    expect((await screen.findByRole('alert')).textContent).toBe('The employee does not exist.')
  })
})
