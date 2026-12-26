import { screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { startSession } from '../../shared/api/session'
import { fromDateTimeInput } from '../../shared/clinicTime'
import { fakeApi, json, problem } from '../../test/fakeApi'
import { renderApp } from '../../test/renderApp'
import type { Appointment } from './api'

const rex = {
  id: 'pet-1',
  ownerId: 'owner-1',
  ownerName: 'Ann Lee',
  name: 'Rex',
  species: 'Dog',
  breed: 'Beagle',
  sex: 'Male',
  dateOfBirth: '2020-05-17',
  coloring: 'Brown',
  chipNumber: null,
}

const veterinarians = [
  { id: 'vet-1', fullName: 'Dana Kim', isActive: true },
  { id: 'vet-2', fullName: 'Eli Ray', isActive: true },
  { id: 'vet-3', fullName: 'Old Vet', isActive: false },
]

// 10:00 on 8 January in Tashkent, and 00:00 on 8 January in New York.
const visit: Appointment = {
  id: 'appointment-1',
  petId: 'pet-1',
  petName: 'Rex',
  veterinarianId: 'vet-1',
  veterinarianName: 'Dana Kim',
  administratorId: 'admin-1',
  administratorName: 'Sam Fox',
  startTime: '2030-01-08T05:00:00+00:00',
  durationMinutes: 45,
  endTime: '2030-01-08T05:45:00+00:00',
  complaint: 'Limping',
  status: 'Scheduled',
  canBeRescheduled: true,
}

const overlap = 'The veterinarian has another appointment at this time.'

type Routes = Parameters<typeof fakeApi>[0]

function signedInAs(role: string, routes: Routes = {}) {
  return fakeApi({
    'GET /api/auth/me': () =>
      json({ id: 'user-1', email: 'me@vetclinic.local', role, employeeId: 'employee-9', timeZone: 'Asia/Tashkent' }),
    'GET /api/veterinarians': () => json(veterinarians),
    'GET /api/pets?search=Re': () => json([rex]),
    'GET /api/pets/pet-1': () => json(rex),
    ...routes,
  })
}

function list(items: Appointment[], totalCount = items.length, page = 1) {
  return () => json({ items, page, pageSize: 20, totalCount })
}

type User = ReturnType<typeof renderApp>['user']

async function choosePet(user: User) {
  await user.type(await screen.findByRole('searchbox', { name: 'Pet name, or full chip number' }), 'Re')
  await user.click(screen.getByRole('button', { name: 'Find pet' }))
  await user.click(await screen.findByRole('button', { name: /^Rex \(Dog/ }))
}

async function fillBooking(user: User) {
  await choosePet(user)
  await user.selectOptions(screen.getByLabelText('Veterinarian'), 'vet-1')
  await user.type(screen.getByLabelText('Start (Asia/Tashkent time)'), '2030-01-08T10:00')
  await user.type(screen.getByLabelText('Complaint'), 'Limping')
}

beforeEach(() => {
  // A browser far from the clinic, so that a time shown or sent in browser time would be wrong.
  vi.stubEnv('TZ', 'America/New_York')
  startSession('token-1')
})

afterEach(() => {
  vi.unstubAllEnvs()
})

describe('clinic time', () => {
  it('runs in a browser time zone other than the clinic one', () => {
    expect(new Date('2030-01-08T05:00:00Z').getHours()).toBe(0)
  })

  it('shows times in the clinic time zone in the table and on the page', async () => {
    signedInAs('Veterinarian', {
      'GET /api/appointments': list([visit]),
      'GET /api/appointments/appointment-1': () => json(visit),
    })
    const { user } = renderApp('/appointments')

    await user.click(await screen.findByRole('link', { name: '2030-01-08 10:00' }))

    expect(await screen.findByRole('heading', { name: 'Appointment of Rex' })).toBeDefined()
    expect(screen.getByText('2030-01-08 10:00')).toBeDefined()
    expect(screen.getByText('2030-01-08 10:45')).toBeDefined()
  })

  it.each([
    ['2030-01-08T10:00', 'Asia/Tashkent', '2030-01-08T05:00Z'],
    ['2030-01-01T02:00', 'Asia/Tashkent', '2029-12-31T21:00Z'],
    // The offset of Berlin changes at 01:00 UTC on this day.
    ['2030-03-31T03:30', 'Europe/Berlin', '2030-03-31T01:30Z'],
    ['', 'Asia/Tashkent', ''],
  ])('reads %s in %s as %s', (value, timeZone, expected) => {
    expect(fromDateTimeInput(value, timeZone)).toBe(expected)
  })
})

describe('appointments table', () => {
  // AC-11
  it('sends every filter with the request and can remove them', async () => {
    const api = signedInAs('Administrator', {
      'GET /api/appointments': list([visit]),
      'GET /api/appointments?status=CheckedIn': list([]),
      'GET /api/appointments?status=CheckedIn&from=2030-01-08': list([]),
      'GET /api/appointments?status=CheckedIn&from=2030-01-08&to=2030-01-09': list([]),
      'GET /api/appointments?status=CheckedIn&from=2030-01-08&to=2030-01-09&veterinarianId=vet-3': list([]),
      'GET /api/appointments?status=CheckedIn&from=2030-01-08&to=2030-01-09&veterinarianId=vet-3&petId=pet-1': list([]),
      'GET /api/appointments?from=2030-01-08&to=2030-01-09&veterinarianId=vet-3&petId=pet-1': list([visit]),
    })
    const { user } = renderApp('/appointments')
    await screen.findByRole('row', { name: /Rex/ })

    await user.selectOptions(screen.getByLabelText('Status'), 'CheckedIn')
    await user.type(screen.getByLabelText('From date'), '2030-01-08')
    await user.type(screen.getByLabelText('To date'), '2030-01-09')
    await user.selectOptions(screen.getByLabelText('Veterinarian'), 'Old Vet (deactivated)')
    await choosePet(user)

    await waitFor(() =>
      expect(api.requests.map((r) => r.path)).toContain(
        '/api/appointments?status=CheckedIn&from=2030-01-08&to=2030-01-09&veterinarianId=vet-3&petId=pet-1',
      ),
    )
    expect(await screen.findByText('No appointments match the filters.')).toBeDefined()

    await user.selectOptions(screen.getByLabelText('Status'), '')

    expect(await screen.findByRole('row', { name: /Rex/ })).toBeDefined()
  })

  it('moves between pages and returns to the first one when a filter changes', async () => {
    const second = { ...visit, id: 'appointment-2', petName: 'Murka' }
    const api = signedInAs('Administrator', {
      'GET /api/appointments': list([visit], 21),
      'GET /api/appointments?page=2': list([second], 21, 2),
      'GET /api/appointments?status=Paid': list([]),
    })
    const { user } = renderApp('/appointments')
    expect(await screen.findByText('Page 1 of 2, 21 in total')).toBeDefined()
    expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Previous' }).disabled).toBe(true)

    await user.click(screen.getByRole('button', { name: 'Next' }))

    expect(await screen.findByRole('row', { name: /Murka/ })).toBeDefined()
    expect(screen.getByText('Page 2 of 2, 21 in total')).toBeDefined()
    expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Next' }).disabled).toBe(true)

    await user.click(screen.getByRole('button', { name: 'Previous' }))
    expect(await screen.findByText('Page 1 of 2, 21 in total')).toBeDefined()

    await user.click(screen.getByRole('button', { name: 'Next' }))
    await screen.findByText('Page 2 of 2, 21 in total')
    await user.selectOptions(screen.getByLabelText('Status'), 'Paid')

    expect(await screen.findByText('No appointments match the filters.')).toBeDefined()
    expect(api.requests.at(-1)?.path).toBe('/api/appointments?status=Paid')
  })

  it('shows the message of a wrong date range next to the date', async () => {
    signedInAs('Administrator', {
      'GET /api/appointments?from=2030-01-09&to=2030-01-08': () =>
        problem(400, { errors: { to: ['The last date cannot be before the first one.'] } }),
    })
    renderApp('/appointments?from=2030-01-09&to=2030-01-08')

    expect(await screen.findByText('The last date cannot be before the first one.')).toBeDefined()
    expect(screen.getByLabelText('To date').getAttribute('aria-invalid')).toBe('true')
  })

  it('says when there are no appointments, and shows a failure with a way to try again', async () => {
    let available = false
    signedInAs('Administrator', {
      'GET /api/appointments': () => (available ? list([])() : problem(403, { detail: 'Refused.' })),
    })
    const { user } = renderApp('/appointments')
    expect((await screen.findByRole('alert')).textContent).toBe('Refused.')

    available = true
    await user.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByText('There are no appointments yet.')).toBeDefined()
  })
})

describe('booking form', () => {
  // User flow 2
  it('books with 30 minutes, after which the appointment is found by filtering on the pet', async () => {
    let booked: Appointment[] = []
    const api = signedInAs('Administrator', {
      'GET /api/appointments': list([]),
      'POST /api/appointments': () => {
        booked = [visit]
        return json(visit)
      },
      'GET /api/appointments/appointment-1': () => json(visit),
      'GET /api/appointments?petId=pet-1': () => list(booked)(),
    })
    const { user } = renderApp('/appointments')
    await user.click(await screen.findByRole('link', { name: 'Book appointment' }))
    expect((await screen.findByLabelText<HTMLInputElement>('Duration in minutes')).value).toBe('30')
    const options = within(screen.getByLabelText('Veterinarian')).getAllByRole('option')
    expect(options.map((option) => option.textContent)).toEqual(['Choose…', 'Dana Kim', 'Eli Ray'])

    await fillBooking(user)
    await user.click(screen.getByRole('button', { name: 'Book' }))

    expect(await screen.findByRole('heading', { name: 'Appointment of Rex' })).toBeDefined()
    expect(api.requests.find((r) => r.method === 'POST')?.body).toEqual({
      petId: 'pet-1',
      veterinarianId: 'vet-1',
      startTime: '2030-01-08T05:00Z',
      durationMinutes: 30,
      complaint: 'Limping',
    })

    await user.click(screen.getByRole('link', { name: 'Appointments' }))
    await choosePet(user)
    expect(await screen.findByRole('row', { name: /2030-01-08 10:00.*Rex.*Dana Kim/ })).toBeDefined()
  })

  // BR-4
  it('shows that the slot is taken and keeps the entered values', async () => {
    signedInAs('Administrator', { 'POST /api/appointments': () => problem(409, { detail: overlap }) })
    const { user } = renderApp('/appointments/new')

    await fillBooking(user)
    await user.click(screen.getByRole('button', { name: 'Book' }))

    expect((await screen.findByRole('alert')).textContent).toBe(overlap)
    expect(screen.getByLabelText<HTMLInputElement>('Start (Asia/Tashkent time)').value).toBe('2030-01-08T10:00')
    expect(screen.getByLabelText<HTMLTextAreaElement>('Complaint').value).toBe('Limping')
  })

  it('shows validation errors of the server next to their fields', async () => {
    const api = signedInAs('Administrator', {
      'POST /api/appointments': () =>
        problem(400, {
          errors: {
            petId: ['Choose an existing pet.'],
            startTime: ['The start cannot be in the past.'],
            durationMinutes: ['Enter a valid duration in whole minutes, above zero.'],
          },
        }),
    })
    const { user } = renderApp('/appointments/new')
    const duration = await screen.findByLabelText('Duration in minutes')
    await user.clear(duration)
    await user.type(duration, '1.5')

    await user.click(screen.getByRole('button', { name: 'Book' }))

    expect(await screen.findByText('Choose an existing pet.')).toBeDefined()
    expect(screen.getByText('The start cannot be in the past.')).toBeDefined()
    expect(screen.getByText('Enter a valid duration in whole minutes, above zero.')).toBeDefined()
    expect(screen.queryByRole('alert')).toBeNull()
    expect(api.requests.find((r) => r.method === 'POST')?.body).toMatchObject({
      petId: null,
      veterinarianId: null,
      startTime: '',
      durationMinutes: 0,
    })
  })
})

describe('reschedule form', () => {
  const routes = (stored: () => Appointment): Routes => ({
    'GET /api/appointments/appointment-1': () => json(stored()),
  })

  // BR-5
  it('is filled with the current values and submits the changed ones in clinic time', async () => {
    let stored = visit
    const api = signedInAs('Administrator', {
      ...routes(() => stored),
      'PUT /api/appointments/appointment-1': () => {
        stored = { ...visit, veterinarianId: 'vet-2', veterinarianName: 'Eli Ray' }
        return json(stored)
      },
    })
    const { user } = renderApp('/appointments/appointment-1')
    await user.click(await screen.findByRole('link', { name: 'Reschedule' }))

    const start = await screen.findByLabelText<HTMLInputElement>('Start (Asia/Tashkent time)')
    const duration = screen.getByLabelText<HTMLInputElement>('Duration in minutes')
    const veterinarian = screen.getByLabelText<HTMLSelectElement>('Veterinarian')
    const complaint = screen.getByLabelText<HTMLTextAreaElement>('Complaint')
    expect([start.value, duration.value, veterinarian.value, complaint.value]).toEqual([
      '2030-01-08T10:00',
      '45',
      'vet-1',
      'Limping',
    ])
    await user.clear(start)
    await user.type(start, '2030-01-09T00:30')
    await user.clear(duration)
    await user.type(duration, '60')
    await user.selectOptions(veterinarian, 'vet-2')
    await user.clear(complaint)
    await user.type(complaint, 'Coughing')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('Eli Ray')).toBeDefined()
    expect(api.requests.find((r) => r.method === 'PUT')?.body).toEqual({
      veterinarianId: 'vet-2',
      startTime: '2030-01-08T19:30Z',
      durationMinutes: 60,
      complaint: 'Coughing',
    })
  })

  // A6
  it('sends an untouched start as it was stored', async () => {
    const stored = { ...visit, startTime: '2030-01-08T05:00:30+00:00' }
    const api = signedInAs('Administrator', {
      ...routes(() => stored),
      'PUT /api/appointments/appointment-1': () => json(stored),
    })
    const { user } = renderApp('/appointments/appointment-1/edit')

    await user.click(await screen.findByRole('button', { name: 'Save' }))

    await waitFor(() =>
      expect(api.requests.find((r) => r.method === 'PUT')?.body).toMatchObject({
        startTime: '2030-01-08T05:00:30+00:00',
      }),
    )
  })

  // BR-4
  it('shows that the slot is taken', async () => {
    signedInAs('Administrator', {
      ...routes(() => visit),
      'PUT /api/appointments/appointment-1': () => problem(409, { detail: overlap }),
    })
    const { user } = renderApp('/appointments/appointment-1/edit')

    await user.click(await screen.findByRole('button', { name: 'Save' }))

    expect((await screen.findByRole('alert')).textContent).toBe(overlap)
    expect(screen.getByRole('heading', { name: 'Reschedule appointment' })).toBeDefined()
  })

  // BR-5
  it('is not offered for an appointment that is not scheduled', async () => {
    const checkedIn: Appointment = { ...visit, status: 'CheckedIn', canBeRescheduled: false }
    signedInAs('Administrator', routes(() => checkedIn))
    const { user } = renderApp('/appointments/appointment-1')

    expect(await screen.findByText('Checked in')).toBeDefined()
    expect(screen.queryByRole('link', { name: 'Reschedule' })).toBeNull()

    await user.click(screen.getByRole('link', { name: 'Appointments' }))
    expect(screen.queryByRole('button', { name: 'Save' })).toBeNull()
  })

  it('has no form at its address for an appointment that is not scheduled', async () => {
    signedInAs('Administrator', routes(() => ({ ...visit, status: 'Closed', canBeRescheduled: false })))
    renderApp('/appointments/appointment-1/edit')

    expect(await screen.findByText('Only a scheduled appointment can be changed.')).toBeDefined()
    expect(screen.queryByRole('button', { name: 'Save' })).toBeNull()
  })
})

describe('appointment pages for a veterinarian', () => {
  // BR-18
  it('shows the table and the page without booking controls', async () => {
    signedInAs('Veterinarian', {
      'GET /api/appointments': list([visit]),
      'GET /api/appointments/appointment-1': () => json(visit),
    })
    const { user } = renderApp('/appointments')

    const link = await screen.findByRole('link', { name: '2030-01-08 10:00' })
    expect(screen.queryByRole('link', { name: 'Book appointment' })).toBeNull()
    await user.click(link)

    expect(await screen.findByRole('heading', { name: 'Appointment of Rex' })).toBeDefined()
    expect(screen.queryByRole('link', { name: 'Reschedule' })).toBeNull()
  })

  it.each(['/appointments/new', '/appointments/appointment-1/edit'])('%s is not shown', async (path) => {
    const api = signedInAs('Veterinarian')
    renderApp(path)

    expect(await screen.findByRole('heading', { name: 'Page not found' })).toBeDefined()
    expect(api.requests.some((r) => r.path.startsWith('/api/appointments'))).toBe(false)
  })
})
