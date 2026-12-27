import { screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it } from 'vitest'
import { startSession } from '../../shared/api/session'
import { fakeApi, json, problem } from '../../test/fakeApi'
import { renderApp } from '../../test/renderApp'
import type { Pet, PetHistory } from './api'

const owner = {
  id: 'owner-1',
  fullName: 'Ann Lee',
  phone: '+998901234567',
  email: null,
  loginEmail: null,
  isDeleted: false,
}

const rex: Pet = {
  id: 'pet-1',
  ownerId: 'owner-1',
  ownerName: 'Ann Lee',
  name: 'Rex',
  species: 'Dog',
  breed: 'Beagle',
  sex: 'Male',
  dateOfBirth: '2020-05-17',
  coloring: 'Brown',
  chipNumber: '981000000000001',
  isDeleted: false,
}

const noHistory: PetHistory = { appointments: [], weights: [], vaccinations: [] }

type Routes = Parameters<typeof fakeApi>[0]

function signedInAs(role: string, routes: Routes = {}) {
  return fakeApi({
    'GET /api/auth/me': () => json({ id: 'user-1', email: 'me@vetclinic.local', role, employeeId: 'employee-9', timeZone: 'Asia/Tashkent' }),
    'GET /api/pets/pet-1/history': () => json(noHistory),
    ...routes,
  })
}

type User = ReturnType<typeof renderApp>['user']

async function search(user: User, text: string) {
  const box = await screen.findByRole('searchbox', { name: 'Name, or full chip number' })
  await user.clear(box)
  await user.type(box, text)
  await user.click(screen.getByRole('button', { name: 'Search' }))
}

async function fillPet(user: User) {
  await user.type(await screen.findByLabelText('Name'), 'Rex')
  await user.selectOptions(screen.getByLabelText('Species'), 'Dog')
  await user.type(screen.getByLabelText('Breed'), 'Beagle')
  await user.selectOptions(screen.getByLabelText('Sex'), 'Male')
  await user.type(screen.getByLabelText('Date of birth'), '2020-05-17')
  await user.type(screen.getByLabelText('Coloring'), 'Brown')
}

beforeEach(() => startSession('token-1'))

describe('pet search', () => {
  // AC-10
  it('shows all pets, then those that match the searched text', async () => {
    const other: Pet = { ...rex, id: 'pet-2', name: 'Murka', chipNumber: null }
    const api = signedInAs('Administrator', {
      'GET /api/pets': () => json([other, rex]),
      'GET /api/pets?search=re': () => json([rex]),
    })
    const { user } = renderApp('/pets')
    await screen.findByRole('row', { name: /Murka/ })

    await search(user, 're')

    const row = await screen.findByRole('row', { name: /Rex/ })
    expect(within(row).getByRole('link', { name: 'Ann Lee' })).toBeDefined()
    expect(screen.queryByRole('row', { name: /Murka/ })).toBeNull()
    expect(api.requests.at(-1)?.path).toBe('/api/pets?search=re')
  })

  it('says when nothing matches', async () => {
    signedInAs('Veterinarian', {
      'GET /api/pets': () => json([]),
      'GET /api/pets?search=981%20000': () => json([]),
    })
    const { user } = renderApp('/pets')
    expect(await screen.findByText('There are no pets yet.')).toBeDefined()

    await search(user, '981 000')

    expect(await screen.findByText('No pets match “981 000”.')).toBeDefined()
  })

  it('shows the message of a failure and can try again', async () => {
    let allowed = false
    signedInAs('Administrator', {
      'GET /api/pets': () => (allowed ? json([rex]) : problem(403, { detail: 'Refused.' })),
    })
    const { user } = renderApp('/pets')

    expect((await screen.findByRole('alert')).textContent).toBe('Refused.')
    allowed = true
    await user.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByRole('row', { name: /Rex/ })).toBeDefined()
  })
})

describe('pet form', () => {
  // User flow 1
  it('adds a pet to an owner, which is then found by part of its name', async () => {
    let pets: Pet[] = []
    const api = signedInAs('Administrator', {
      'GET /api/owners/owner-1': () => json(owner),
      'GET /api/pets?ownerId=owner-1': () => json(pets),
      'POST /api/pets': () => {
        pets = [rex]
        return json(rex)
      },
      'GET /api/pets/pet-1': () => json(rex),
      'GET /api/pets': () => json(pets),
      'GET /api/pets?search=Re': () => json(pets),
    })
    const { user } = renderApp('/owners/owner-1')
    expect(await screen.findByText('This owner has no pets yet.')).toBeDefined()

    await user.click(screen.getByRole('link', { name: 'Add pet' }))
    await fillPet(user)
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('heading', { name: 'Rex' })).toBeDefined()
    expect(api.requests.find((r) => r.method === 'POST')?.body).toEqual({
      ownerId: 'owner-1',
      name: 'Rex',
      species: 'Dog',
      breed: 'Beagle',
      sex: 'Male',
      dateOfBirth: '2020-05-17',
      coloring: 'Brown',
      chipNumber: null,
    })
    await user.click(screen.getByRole('link', { name: 'Pets' }))
    await search(user, 'Re')
    expect(await screen.findByRole('row', { name: /Rex/ })).toBeDefined()
  })

  it('shows validation errors of the server next to their fields', async () => {
    signedInAs('Administrator', {
      'GET /api/owners/owner-1': () => json(owner),
      'POST /api/pets': () =>
        problem(400, {
          errors: { species: ['Species must be Dog, Cat or Other.'], dateOfBirth: ['Enter the date of birth.'] },
        }),
    })
    const { user } = renderApp('/owners/owner-1/pets/new')

    await user.type(await screen.findByLabelText('Name'), 'Rex')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(
      await screen.findByRole('combobox', { name: 'Species', description: 'Species must be Dog, Cat or Other.' }),
    ).toBeDefined()
    expect(screen.getByText('Enter the date of birth.')).toBeDefined()
    expect(screen.getByLabelText<HTMLInputElement>('Name').value).toBe('Rex')
    expect(screen.queryByRole('alert')).toBeNull()
  })

  // BR-14
  it('shows that the chip number belongs to another pet', async () => {
    signedInAs('Administrator', {
      'GET /api/owners/owner-1': () => json(owner),
      'POST /api/pets': () => problem(409, { detail: 'This chip number belongs to another pet.' }),
    })
    const { user } = renderApp('/owners/owner-1/pets/new')

    await user.click(await screen.findByRole('button', { name: 'Save' }))

    expect((await screen.findByRole('alert')).textContent).toBe('This chip number belongs to another pet.')
  })

  it('is filled with the pet and shows the changed values after saving', async () => {
    let stored = rex
    const api = signedInAs('Administrator', {
      'GET /api/pets/pet-1': () => json(stored),
      'PUT /api/pets/pet-1': () => {
        stored = { ...rex, name: 'Max' }
        return json(stored)
      },
    })
    const { user } = renderApp('/pets/pet-1')

    await user.click(await screen.findByRole('link', { name: 'Edit' }))
    const name = await screen.findByLabelText<HTMLInputElement>('Name')
    expect(name.value).toBe('Rex')
    expect(screen.getByLabelText<HTMLSelectElement>('Species').value).toBe('Dog')
    expect(screen.getByLabelText<HTMLInputElement>('Date of birth').value).toBe('2020-05-17')
    await user.clear(name)
    await user.type(name, 'Max')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('heading', { name: 'Max' })).toBeDefined()
    expect(api.requests.find((r) => r.method === 'PUT')?.body).toEqual({
      name: 'Max',
      species: 'Dog',
      breed: 'Beagle',
      sex: 'Male',
      dateOfBirth: '2020-05-17',
      coloring: 'Brown',
      chipNumber: '981000000000001',
    })
  })
})

describe('pet pages for a veterinarian', () => {
  it('shows the owner, the pet and its data without any way to change them', async () => {
    signedInAs('Veterinarian', {
      'GET /api/owners/owner-1': () => json(owner),
      'GET /api/pets?ownerId=owner-1': () => json([rex]),
      'GET /api/pets/pet-1': () => json(rex),
    })
    const { user } = renderApp('/owners/owner-1')

    const link = await screen.findByRole('link', { name: 'Rex' })
    expect(screen.queryByRole('link', { name: 'Add pet' })).toBeNull()
    await user.click(link)

    expect(await screen.findByRole('heading', { name: 'Rex' })).toBeDefined()
    expect(screen.getByText('981000000000001')).toBeDefined()
    expect(screen.queryByRole('link', { name: 'Edit' })).toBeNull()
  })

  it.each(['/owners/owner-1/pets/new', '/pets/pet-1/edit'])('%s is not shown', async (path) => {
    const api = signedInAs('Veterinarian')
    renderApp(path)

    expect(await screen.findByRole('heading', { name: 'Page not found' })).toBeDefined()
    expect(api.requests.some((r) => r.path.startsWith('/api/pets'))).toBe(false)
  })
})

describe('pet deletion', () => {
  // AC-13
  it('deletes the pet only after a confirmation, after which it is marked and gone from the list', async () => {
    let stored = rex
    const api = signedInAs('Administrator', {
      'GET /api/pets': () => json(stored.isDeleted ? [] : [stored]),
      'GET /api/pets/pet-1': () => json(stored),
      'DELETE /api/pets/pet-1': () => {
        stored = { ...rex, isDeleted: true }
        return new Response(null, { status: 204 })
      },
    })
    const { user } = renderApp('/pets/pet-1')
    const deletions = () => api.requests.filter((r) => r.method === 'DELETE')

    await user.click(await screen.findByRole('button', { name: 'Delete pet' }))
    const dialog = within(screen.getByRole('dialog', { name: 'Delete pet' }))
    expect(dialog.getByText(/^Rex will leave .* This cannot be undone\.$/)).toBeDefined()
    await user.click(dialog.getByRole('button', { name: 'Back' }))
    expect(screen.queryByRole('dialog')).toBeNull()
    expect(deletions()).toHaveLength(0)

    await user.click(screen.getByRole('button', { name: 'Delete pet' }))
    await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Delete pet' }))

    expect(await screen.findByText('This pet is deleted.')).toBeDefined()
    expect(deletions()).toHaveLength(1)
    expect(screen.queryByRole('dialog')).toBeNull()
    expect(screen.queryByRole('button', { name: 'Delete pet' })).toBeNull()
    expect(screen.queryByRole('link', { name: 'Edit' })).toBeNull()

    await user.click(screen.getByRole('link', { name: 'Pets' }))
    expect(await screen.findByText('There are no pets yet.')).toBeDefined()
  })

  // BR-16
  it('shows why the pet cannot be deleted and keeps it', async () => {
    const refused = 'The pet has an appointment that is not closed or cancelled, and cannot be deleted.'
    signedInAs('Administrator', {
      'GET /api/pets/pet-1': () => json(rex),
      'DELETE /api/pets/pet-1': () => problem(409, { detail: refused }),
    })
    const { user } = renderApp('/pets/pet-1')

    await user.click(await screen.findByRole('button', { name: 'Delete pet' }))
    const dialog = within(screen.getByRole('dialog'))
    await user.click(dialog.getByRole('button', { name: 'Delete pet' }))

    expect((await dialog.findByRole('alert')).textContent).toBe(refused)
    await user.click(dialog.getByRole('button', { name: 'Back' }))
    expect(screen.getByRole('link', { name: 'Edit' })).toBeDefined()
    expect(screen.queryByText('This pet is deleted.')).toBeNull()
  })

  // BR-18
  it('is not offered to a veterinarian', async () => {
    signedInAs('Veterinarian', { 'GET /api/pets/pet-1': () => json(rex) })
    renderApp('/pets/pet-1')

    expect(await screen.findByRole('heading', { name: 'Rex' })).toBeDefined()
    expect(screen.queryByRole('button', { name: 'Delete pet' })).toBeNull()
  })
})

describe('pet card history', () => {
  // 19:30 UTC is already the next day in the clinic.
  const history: PetHistory = {
    appointments: [
      {
        id: 'appointment-2',
        startTime: '2026-03-10T19:30:00Z',
        veterinarianName: 'Vera Vet',
        status: 'InProgress',
        diagnosis: null,
      },
      {
        id: 'appointment-1',
        startTime: '2026-01-05T04:00:00Z',
        veterinarianName: 'Victor Vet',
        status: 'Closed',
        diagnosis: 'Otitis',
      },
    ],
    weights: [
      { appointmentId: 'appointment-1', startTime: '2026-01-05T04:00:00Z', weight: 4.25 },
      { appointmentId: 'appointment-2', startTime: '2026-03-10T19:30:00Z', weight: 4.5 },
    ],
    vaccinations: [
      {
        lineItemId: 'item-1',
        appointmentId: 'appointment-1',
        startTime: '2026-01-05T04:00:00Z',
        name: 'Rabies',
        quantity: 1,
      },
    ],
  }

  async function rowsOf(title: string) {
    const table = await screen.findByRole('table', { name: title })
    return within(table)
      .getAllByRole('row')
      .slice(1)
      .map((row) => within(row).getAllByRole('cell').map((cell) => cell.textContent))
  }

  // BR-7
  it.each(['Administrator', 'Veterinarian'])(
    'shows a %s the appointments, weights and vaccinations with links to the appointments',
    async (role) => {
      signedInAs(role, {
        'GET /api/pets/pet-1': () => json(rex),
        'GET /api/pets/pet-1/history': () => json(history),
      })
      renderApp('/pets/pet-1')

      expect(await rowsOf('Appointments')).toEqual([
        ['11 Mar 2026, 00:30', 'Vera Vet', 'In progress', ''],
        ['5 Jan 2026, 09:00', 'Victor Vet', 'Closed', 'Otitis'],
      ])
      expect(await rowsOf('Weight history')).toEqual([
        ['11 Mar 2026, 00:30', '4.5 kg'],
        ['5 Jan 2026, 09:00', '4.25 kg'],
      ])
      expect(await rowsOf('Vaccinations')).toEqual([['5 Jan 2026, 09:00', 'Rabies', '1']])
      const link = within(screen.getByRole('table', { name: 'Vaccinations' })).getByRole('link')
      expect(link.getAttribute('href')).toBe('/appointments/appointment-1')
    },
  )

  it('says in each section that there is nothing yet', async () => {
    signedInAs('Veterinarian', { 'GET /api/pets/pet-1': () => json(rex) })
    renderApp('/pets/pet-1')

    expect(await screen.findByText('This pet has no appointments yet.')).toBeDefined()
    expect(screen.getByText('No weight has been recorded.')).toBeDefined()
    expect(screen.getByText('No vaccinations have been recorded.')).toBeDefined()
    expect(screen.queryByRole('table')).toBeNull()
  })

  it('shows the message of a failure and can try again, with the pet still shown', async () => {
    let allowed = false
    signedInAs('Administrator', {
      'GET /api/pets/pet-1': () => json(rex),
      'GET /api/pets/pet-1/history': () => (allowed ? json(history) : problem(403, { detail: 'Refused.' })),
    })
    const { user } = renderApp('/pets/pet-1')

    expect((await screen.findByRole('alert')).textContent).toBe('Refused.')
    expect(screen.getByRole('heading', { name: 'Rex' })).toBeDefined()
    allowed = true
    await user.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await rowsOf('Appointments')).toHaveLength(2)
  })

  // AC-13, BR-15
  it('opens the card of a deleted pet from its appointment, marked as deleted', async () => {
    signedInAs('Veterinarian', {
      'GET /api/appointments/appointment-1': () =>
        json({
          id: 'appointment-1',
          petId: 'pet-1',
          petName: 'Rex',
          veterinarianId: 'employee-9',
          veterinarianName: 'Victor Vet',
          administratorName: 'Ada Admin',
          startTime: '2026-01-05T04:00:00Z',
          endTime: '2026-01-05T04:30:00Z',
          durationMinutes: 30,
          complaint: 'Scratching',
          weight: 4.25,
          anamnesis: null,
          examinationNotes: null,
          diagnosis: 'Otitis',
          status: 'Closed',
          canBeRescheduled: false,
          canEditMedicalRecord: false,
          canRecordPayment: false,
          availableTransitions: [],
          lineItems: [],
          prescriptions: [],
          payments: [],
          total: 0,
          balance: 0,
        }),
      'GET /api/pets/pet-1': () => json({ ...rex, isDeleted: true }),
      'GET /api/pets/pet-1/history': () => json(history),
    })
    const { user } = renderApp('/appointments/appointment-1')

    await user.click(await screen.findByRole('link', { name: 'Rex' }))

    expect(await screen.findByText('This pet is deleted.')).toBeDefined()
    expect(await rowsOf('Appointments')).toHaveLength(2)
  })
})
