import { screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { startSession } from '../../shared/api/session'
import { fromDateTimeInput } from '../../shared/clinicTime'
import { fakeApi, json, problem } from '../../test/fakeApi'
import { renderApp } from '../../test/renderApp'
import type { Appointment, AppointmentStatus, AuditEntry, LineItem, Payment, Prescription } from './api'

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
  isDeleted: false,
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
  weight: null,
  anamnesis: null,
  examinationNotes: null,
  diagnosis: null,
  status: 'Scheduled',
  canBeRescheduled: true,
  canEditMedicalRecord: false,
  availableTransitions: [],
  lineItems: [],
  total: 0,
  prescriptions: [],
  payments: [],
  balance: 0,
  canRecordPayment: false,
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
    'GET /api/appointments/appointment-1/audit': () => json([]),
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

    await user.click(await screen.findByRole('link', { name: '8 Jan 2030, 10:00' }))

    expect(await screen.findByRole('heading', { name: 'Appointment of Rex' })).toBeDefined()
    expect(screen.getByText('8 Jan 2030, 10:00')).toBeDefined()
    expect(screen.getByText('8 Jan 2030, 10:45')).toBeDefined()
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

  it('removes all filters and the searched pet name with "Clear filters"', async () => {
    const api = signedInAs('Administrator', {
      'GET /api/appointments': list([visit]),
      'GET /api/appointments?status=Paid': list([]),
    })
    const { user } = renderApp('/appointments')
    const clear = await screen.findByRole<HTMLButtonElement>('button', { name: 'Clear filters' })
    expect(clear.disabled).toBe(true)
    await user.type(screen.getByRole('searchbox', { name: 'Pet name, or full chip number' }), 'Re')
    await user.selectOptions(screen.getByLabelText('Status'), 'Paid')
    await screen.findByText('No appointments match the filters.')

    await user.click(clear)

    expect(await screen.findByRole('row', { name: /Rex/ })).toBeDefined()
    expect(screen.getByLabelText<HTMLSelectElement>('Status').value).toBe('')
    expect(screen.getByLabelText<HTMLInputElement>('Pet name, or full chip number').value).toBe('')
    expect(clear.disabled).toBe(true)
    expect(api.requests.at(-1)?.path).not.toContain('status=')
  })

  it('has no page buttons when there is one page', async () => {
    signedInAs('Administrator', { 'GET /api/appointments': list([visit]) })
    renderApp('/appointments')

    await screen.findByRole('row', { name: /Rex/ })
    expect(screen.queryByRole('navigation', { name: 'Pages' })).toBeNull()
  })

  it('offers the way back from a page after the only one', async () => {
    signedInAs('Administrator', { 'GET /api/appointments?page=3': list([], 1, 3) })
    renderApp('/appointments?page=3')

    expect(await screen.findByRole('button', { name: 'Previous' })).toBeDefined()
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
    expect(await screen.findByRole('row', { name: /8 Jan 2030, 10:00.*Rex.*Dana Kim/ })).toBeDefined()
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

    await waitFor(() => expect(shownStatus()).toBe('Checked in'))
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

    const link = await screen.findByRole('link', { name: '8 Jan 2030, 10:00' })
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

const transitionsPath = 'POST /api/appointments/appointment-1/transitions'

function inStatus(status: AppointmentStatus, ...transitions: [AppointmentStatus, boolean][]): Appointment {
  return {
    ...visit,
    status,
    canBeRescheduled: status === 'Scheduled',
    availableTransitions: transitions.map(([to, requiresReason]) => ({ to, requiresReason })),
  }
}

function shownStatus() {
  // The text of the table of facts, not of the buttons and the audit log.
  return screen.getByText('Status', { selector: 'dt' }).nextElementSibling?.textContent
}

function statusButtons() {
  const section = screen.getByRole('region', { name: 'Change status' })
  return within(section)
    .getAllByRole('button')
    .map((button) => button.textContent)
}

describe('status actions', () => {
  // BR-1
  it('shows only the transitions that the server returned', async () => {
    signedInAs('Administrator', {
      'GET /api/appointments/appointment-1': () =>
        json(inStatus('CheckedIn', ['Cancelled', true], ['Scheduled', true])),
    })
    renderApp('/appointments/appointment-1')

    await screen.findByRole('region', { name: 'Change status' })
    expect(statusButtons()).toEqual(['Move to Cancelled', 'Move to Scheduled'])
  })

  it('shows no actions when the server returned no transition', async () => {
    signedInAs('Administrator', { 'GET /api/appointments/appointment-1': () => json(inStatus('Closed')) })
    renderApp('/appointments/appointment-1')

    await waitFor(() => expect(shownStatus()).toBe('Closed'))
    expect(screen.queryByRole('region', { name: 'Change status' })).toBeNull()
    expect(screen.queryByRole('button', { name: /^Move to/ })).toBeNull()
  })

  it.each<[string, string, AppointmentStatus, AppointmentStatus, string, string]>([
    ['T1', 'Administrator', 'Scheduled', 'CheckedIn', 'Move to Checked in', 'Checked in'],
    ['T2', 'Veterinarian', 'CheckedIn', 'InProgress', 'Move to In progress', 'In progress'],
    ['T3', 'Veterinarian', 'InProgress', 'Ready', 'Move to Ready', 'Ready'],
    ['T4', 'Administrator', 'Ready', 'Paid', 'Move to Paid', 'Paid'],
    ['T7', 'Veterinarian', 'OnHold', 'InProgress', 'Move to In progress', 'In progress'],
  ])('%s: %s moves %s to %s with one click', async (_edge, role, from, to, button, shown) => {
    let stored = inStatus(from, [to, false])
    const api = signedInAs(role, {
      'GET /api/appointments/appointment-1': () => json(stored),
      [transitionsPath]: () => json((stored = inStatus(to))),
    })
    const { user } = renderApp('/appointments/appointment-1')

    await user.click(await screen.findByRole('button', { name: button }))

    await waitFor(() => expect(shownStatus()).toBe(shown))
    expect(api.requests.filter((r) => r.method === 'POST').map((r) => r.body)).toEqual([{ to, reason: null }])
    expect(screen.queryByRole('button', { name: button })).toBeNull()
  })

  it.each<[string, string, AppointmentStatus, AppointmentStatus, string, string]>([
    ['T6', 'Veterinarian', 'InProgress', 'OnHold', 'Move to On hold', 'On hold'],
    ['T8', 'Administrator', 'Scheduled', 'Cancelled', 'Move to Cancelled', 'Cancelled'],
    ['T9', 'Administrator', 'CheckedIn', 'Cancelled', 'Move to Cancelled', 'Cancelled'],
    ['R1', 'Administrator', 'CheckedIn', 'Scheduled', 'Move to Scheduled', 'Scheduled'],
    ['R2', 'Administrator', 'InProgress', 'CheckedIn', 'Move to Checked in', 'Checked in'],
    ['R3', 'Administrator', 'Ready', 'InProgress', 'Move to In progress', 'In progress'],
    ['R4', 'Administrator', 'Paid', 'Ready', 'Move to Ready', 'Ready'],
  ])('%s: %s moves %s to %s only with a reason', async (_edge, role, from, to, button, shown) => {
    let stored = inStatus(from, [to, true])
    const before = stored
    const api = signedInAs(role, {
      'GET /api/appointments/appointment-1': () => json(stored),
      [transitionsPath]: () => json((stored = inStatus(to))),
    })
    const { user } = renderApp('/appointments/appointment-1')

    await user.click(await screen.findByRole('button', { name: button }))
    const dialog = within(await screen.findByRole('dialog', { name: button }))
    await user.click(dialog.getByRole('button', { name: button }))
    expect(dialog.getByText('Reason is required.')).toBeDefined()
    await user.type(dialog.getByLabelText('Reason'), '   ')
    await user.click(dialog.getByRole('button', { name: button }))

    expect(dialog.getByLabelText('Reason').getAttribute('aria-invalid')).toBe('true')
    expect(api.requests.some((r) => r.method === 'POST')).toBe(false)
    expect(stored).toBe(before)

    await user.type(dialog.getByLabelText('Reason'), 'Wrong pet')
    await user.click(dialog.getByRole('button', { name: button }))

    await waitFor(() => expect(shownStatus()).toBe(shown))
    expect(screen.queryByRole('dialog')).toBeNull()
    expect(api.requests.filter((r) => r.method === 'POST').map((r) => r.body)).toEqual([
      { to, reason: '   Wrong pet' },
    ])
  })

  it('T5: asks for confirmation before closing, without a reason', async () => {
    let stored = inStatus('Paid', ['Closed', false])
    const api = signedInAs('Administrator', {
      'GET /api/appointments/appointment-1': () => json(stored),
      [transitionsPath]: () => json((stored = inStatus('Closed'))),
    })
    const { user } = renderApp('/appointments/appointment-1')

    await user.click(await screen.findByRole('button', { name: 'Move to Closed' }))
    const dialog = within(screen.getByRole('dialog', { name: 'Move to Closed' }))
    expect(dialog.getByText('This cannot be undone.')).toBeDefined()
    expect(dialog.queryByLabelText('Reason')).toBeNull()
    await user.click(dialog.getByRole('button', { name: 'Back' }))

    expect(screen.queryByRole('dialog')).toBeNull()
    expect(shownStatus()).toBe('Paid')
    expect(api.requests.some((r) => r.method === 'POST')).toBe(false)

    await user.click(screen.getByRole('button', { name: 'Move to Closed' }))
    await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Move to Closed' }))

    await waitFor(() => expect(shownStatus()).toBe('Closed'))
    expect(screen.queryByRole('dialog')).toBeNull()
    expect(api.requests.filter((r) => r.method === 'POST').map((r) => r.body)).toEqual([
      { to: 'Closed', reason: null },
    ])
  })

  it('changes nothing when the dialog is left, and returns the focus', async () => {
    const api = signedInAs('Administrator', {
      'GET /api/appointments/appointment-1': () => json(inStatus('Scheduled', ['Cancelled', true])),
    })
    const { user } = renderApp('/appointments/appointment-1')

    await user.click(await screen.findByRole('button', { name: 'Move to Cancelled' }))
    await user.type(screen.getByLabelText('Reason'), 'Owner called')
    await user.click(screen.getByRole('button', { name: 'Back' }))

    expect(screen.queryByRole('dialog')).toBeNull()
    expect(document.activeElement).toBe(screen.getByRole('button', { name: 'Move to Cancelled' }))
    expect(shownStatus()).toBe('Scheduled')
    expect(api.requests.some((r) => r.method === 'POST')).toBe(false)
  })

  // T3
  it('shows what is missing after a 409 and keeps the status', async () => {
    const missing = 'The appointment cannot move to Ready yet. The diagnosis is not filled in.'
    const api = signedInAs('Veterinarian', {
      'GET /api/appointments/appointment-1': () => json(inStatus('InProgress', ['Ready', false], ['OnHold', true])),
      [transitionsPath]: () => problem(409, { detail: missing }),
    })
    const { user } = renderApp('/appointments/appointment-1')

    await user.click(await screen.findByRole('button', { name: 'Move to Ready' }))

    expect((await screen.findByRole('alert')).textContent).toBe(missing)
    // The appointment is loaded again, and the message stays.
    await waitFor(() =>
      expect(api.requests.filter((r) => r.path === '/api/appointments/appointment-1')).toHaveLength(2),
    )
    expect(shownStatus()).toBe('In progress')
    expect(screen.getByRole('alert').textContent).toBe(missing)
    expect(statusButtons()).toEqual(['Move to Ready', 'Move to On hold'])
  })

  // R2
  it('shows a 409 in the dialog and keeps the reason and the status', async () => {
    const refused = 'The appointment cannot move to CheckedIn yet. Line items must be removed first.'
    signedInAs('Administrator', {
      'GET /api/appointments/appointment-1': () => json(inStatus('InProgress', ['CheckedIn', true])),
      [transitionsPath]: () => problem(409, { detail: refused }),
    })
    const { user } = renderApp('/appointments/appointment-1')

    await user.click(await screen.findByRole('button', { name: 'Move to Checked in' }))
    const dialog = within(screen.getByRole('dialog'))
    await user.type(dialog.getByLabelText('Reason'), 'Started by mistake')
    await user.click(dialog.getByRole('button', { name: 'Move to Checked in' }))

    expect((await dialog.findByRole('alert')).textContent).toBe(refused)
    expect(dialog.getByLabelText<HTMLTextAreaElement>('Reason').value).toBe('Started by mistake')
    expect(shownStatus()).toBe('In progress')

    await user.click(dialog.getByRole('button', { name: 'Back' }))
    expect(screen.queryByRole('alert')).toBeNull()
  })

  it('shows the new status after a 409 caused by a change of somebody else', async () => {
    let stored = inStatus('Scheduled', ['CheckedIn', false])
    const refused = 'An appointment cannot move from Cancelled to CheckedIn.'
    signedInAs('Administrator', {
      'GET /api/appointments/appointment-1': () => json(stored),
      [transitionsPath]: () => {
        stored = inStatus('Cancelled')
        return problem(409, { detail: refused })
      },
    })
    const { user } = renderApp('/appointments/appointment-1')

    await user.click(await screen.findByRole('button', { name: 'Move to Checked in' }))

    await waitFor(() => expect(shownStatus()).toBe('Cancelled'))
    expect(screen.getByRole('alert').textContent).toBe(refused)
    expect(screen.queryByRole('button', { name: /^Move to/ })).toBeNull()
  })

  it('shows the message of the server about the reason next to the field', async () => {
    signedInAs('Administrator', {
      'GET /api/appointments/appointment-1': () => json(inStatus('Scheduled', ['Cancelled', true])),
      [transitionsPath]: () => problem(400, { errors: { reason: ['Reason can have at most 1000 characters.'] } }),
    })
    const { user } = renderApp('/appointments/appointment-1')

    await user.click(await screen.findByRole('button', { name: 'Move to Cancelled' }))
    const dialog = within(screen.getByRole('dialog'))
    await user.type(dialog.getByLabelText('Reason'), 'Long')
    await user.click(dialog.getByRole('button', { name: 'Move to Cancelled' }))

    expect(await dialog.findByText('Reason can have at most 1000 characters.')).toBeDefined()
    expect(dialog.getByLabelText('Reason').getAttribute('aria-invalid')).toBe('true')
    expect(dialog.queryByRole('alert')).toBeNull()
  })

  it('shows the new status in the table afterwards', async () => {
    let stored = inStatus('Scheduled', ['CheckedIn', false])
    signedInAs('Administrator', {
      'GET /api/appointments': () => list([stored])(),
      'GET /api/appointments/appointment-1': () => json(stored),
      [transitionsPath]: () => json((stored = inStatus('CheckedIn'))),
    })
    const { user } = renderApp('/appointments')
    await user.click(await screen.findByRole('link', { name: '8 Jan 2030, 10:00' }))
    await user.click(await screen.findByRole('button', { name: 'Move to Checked in' }))
    await waitFor(() => expect(shownStatus()).toBe('Checked in'))

    await user.click(screen.getByRole('link', { name: 'Appointments' }))

    expect(await screen.findByRole('row', { name: /Rex.*Checked in/ })).toBeDefined()
  })
})

describe('progress line', () => {
  async function steps() {
    const progress = await screen.findByRole('list', { name: 'Progress' })
    return within(progress).getAllByRole('listitem')
  }

  it.each<[AppointmentStatus, string]>([
    ['Scheduled', 'Scheduled'],
    ['CheckedIn', 'Checked in'],
    ['InProgress', 'In progress'],
    ['OnHold', 'On hold'],
    ['Ready', 'Ready'],
    ['Paid', 'Paid'],
    ['Closed', 'Closed'],
  ])('marks the step of %s and has no control', async (status, name) => {
    signedInAs('Administrator', { 'GET /api/appointments/appointment-1': () => json(inStatus(status)) })
    renderApp('/appointments/appointment-1')

    const items = await steps()
    expect(items).toHaveLength(6)
    expect(items.filter((item) => item.getAttribute('aria-current') === 'step').map((item) => item.textContent)).toEqual([
      name,
    ])
    expect(within(screen.getByRole('list', { name: 'Progress' })).queryByRole('button')).toBeNull()
  })

  it('says that a cancelled appointment is cancelled and marks no step', async () => {
    signedInAs('Administrator', { 'GET /api/appointments/appointment-1': () => json(inStatus('Cancelled')) })
    renderApp('/appointments/appointment-1')

    const items = await steps()
    expect(items.some((item) => item.hasAttribute('aria-current'))).toBe(false)
    expect(screen.getByText('This appointment is cancelled.')).toBeDefined()
  })
})

describe('medical record', () => {
  const savePath = 'PUT /api/appointments/appointment-1/medical-record'
  const recorded: Appointment = {
    ...inStatus('InProgress'),
    weight: 4.25,
    anamnesis: 'Limps since Monday',
    examinationNotes: 'Swollen paw',
    diagnosis: 'Sprain',
    canEditMedicalRecord: true,
  }

  function section() {
    return within(screen.getByRole('region', { name: 'Medical record' }))
  }

  function shownFields() {
    return section()
      .getAllByRole('definition')
      .map((definition) => definition.textContent)
  }

  // BR-6
  it('is a form that saves all four fields when the server allows editing', async () => {
    let stored: Appointment = { ...inStatus('InProgress'), canEditMedicalRecord: true }
    const api = signedInAs('Veterinarian', {
      'GET /api/appointments/appointment-1': () => json(stored),
      [savePath]: ({ body }) => json((stored = { ...stored, ...(body as Partial<Appointment>) })),
    })
    const { user } = renderApp('/appointments/appointment-1')

    await user.type(await screen.findByLabelText('Weight in kg'), '4.25')
    await user.type(screen.getByLabelText('Anamnesis'), 'Limps since Monday')
    await user.type(screen.getByLabelText('Examination notes'), 'Swollen paw')
    await user.type(screen.getByLabelText('Diagnosis'), 'Sprain ')
    expect(section().getByRole('status').textContent).toBe('There are unsaved changes.')
    await user.click(screen.getByRole('button', { name: 'Save medical record' }))

    await waitFor(() => expect(section().getByRole('status').textContent).toBe('Saved.'))
    expect(api.requests.find((r) => r.method === 'PUT')?.body).toEqual({
      weight: 4.25,
      anamnesis: 'Limps since Monday',
      examinationNotes: 'Swollen paw',
      diagnosis: 'Sprain',
    })
  })

  it('is filled with the stored values and sends an emptied field as empty', async () => {
    const api = signedInAs('Veterinarian', {
      'GET /api/appointments/appointment-1': () => json(recorded),
      [savePath]: () => json({ ...recorded, weight: null }),
    })
    const { user } = renderApp('/appointments/appointment-1')

    const weight = await screen.findByLabelText<HTMLInputElement>('Weight in kg')
    expect(weight.value).toBe('4.25')
    expect(screen.getByLabelText<HTMLTextAreaElement>('Anamnesis').value).toBe('Limps since Monday')
    expect(screen.getByLabelText<HTMLTextAreaElement>('Examination notes').value).toBe('Swollen paw')
    expect(screen.getByLabelText<HTMLTextAreaElement>('Diagnosis').value).toBe('Sprain')
    expect(section().getByRole('status').textContent).toBe('')
    await user.clear(weight)
    await user.click(screen.getByRole('button', { name: 'Save medical record' }))

    await waitFor(() => expect(api.requests.some((r) => r.method === 'PUT')).toBe(true))
    expect(api.requests.find((r) => r.method === 'PUT')?.body).toEqual({
      weight: null,
      anamnesis: 'Limps since Monday',
      examinationNotes: 'Swollen paw',
      diagnosis: 'Sprain',
    })
  })

  it.each(['Administrator', 'Veterinarian'])('is read-only for this %s when the server does not allow editing', async (role) => {
    signedInAs(role, {
      'GET /api/appointments/appointment-1': () => json({ ...recorded, canEditMedicalRecord: false }),
    })
    renderApp('/appointments/appointment-1')

    expect(await screen.findByRole('heading', { name: 'Medical record' })).toBeDefined()
    expect(shownFields()).toEqual(['4.25 kg', 'Limps since Monday', 'Swollen paw', 'Sprain'])
    expect(section().queryByRole('textbox')).toBeNull()
    expect(section().queryByRole('button')).toBeNull()
  })

  it('says which fields are not recorded when it is read-only', async () => {
    signedInAs('Veterinarian', { 'GET /api/appointments/appointment-1': () => json(visit) })
    renderApp('/appointments/appointment-1')

    expect(await screen.findByRole('heading', { name: 'Medical record' })).toBeDefined()
    expect(shownFields()).toEqual(['Not recorded', 'Not recorded', 'Not recorded', 'Not recorded'])
  })

  it('becomes read-only when the appointment leaves In progress', async () => {
    let stored: Appointment = { ...recorded, availableTransitions: [{ to: 'Ready', requiresReason: false }] }
    signedInAs('Veterinarian', {
      'GET /api/appointments/appointment-1': () => json(stored),
      [transitionsPath]: () =>
        json((stored = { ...stored, status: 'Ready', canEditMedicalRecord: false, availableTransitions: [] })),
    })
    const { user } = renderApp('/appointments/appointment-1')

    await user.click(await screen.findByRole('button', { name: 'Move to Ready' }))

    await waitFor(() => expect(shownFields()[3]).toBe('Sprain'))
    expect(section().queryByRole('textbox')).toBeNull()
  })

  const lossWarning = 'Unsaved changes in the medical record will be lost.'

  it('asks before a status change that would lose unsaved changes, and "Back" keeps them', async () => {
    let stored: Appointment = { ...recorded, availableTransitions: [{ to: 'Ready', requiresReason: false }] }
    const api = signedInAs('Veterinarian', {
      'GET /api/appointments/appointment-1': () => json(stored),
      [transitionsPath]: () =>
        json((stored = { ...stored, status: 'Ready', canEditMedicalRecord: false, availableTransitions: [] })),
    })
    const { user } = renderApp('/appointments/appointment-1')
    const diagnosis = await screen.findByLabelText<HTMLTextAreaElement>('Diagnosis')
    await user.type(diagnosis, ' of the left paw')

    await user.click(screen.getByRole('button', { name: 'Move to Ready' }))
    const dialog = within(screen.getByRole('dialog', { name: 'Move to Ready' }))
    expect(dialog.getByText(lossWarning)).toBeDefined()
    expect(dialog.queryByText('This cannot be undone.')).toBeNull()
    await user.click(dialog.getByRole('button', { name: 'Back' }))

    expect(screen.queryByRole('dialog')).toBeNull()
    expect(diagnosis.isConnected).toBe(true)
    expect(diagnosis.value).toBe('Sprain of the left paw')
    expect(shownStatus()).toBe('In progress')
    expect(api.requests.some((r) => r.method !== 'GET')).toBe(false)

    await user.click(screen.getByRole('button', { name: 'Move to Ready' }))
    await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Move to Ready' }))

    await waitFor(() => expect(shownStatus()).toBe('Ready'))
    expect(screen.queryByRole('dialog')).toBeNull()
    expect(shownFields()[3]).toBe('Sprain')
    expect(api.requests.filter((r) => r.method !== 'GET').map((r) => r.body)).toEqual([{ to: 'Ready', reason: null }])
  })

  it('warns about unsaved changes in the dialog that asks for the reason', async () => {
    let stored: Appointment = { ...recorded, availableTransitions: [{ to: 'OnHold', requiresReason: true }] }
    const api = signedInAs('Veterinarian', {
      'GET /api/appointments/appointment-1': () => json(stored),
      [transitionsPath]: () =>
        json((stored = { ...stored, status: 'OnHold', canEditMedicalRecord: false, availableTransitions: [] })),
    })
    const { user } = renderApp('/appointments/appointment-1')

    await user.click(await screen.findByRole('button', { name: 'Move to On hold' }))
    expect(screen.queryByText(lossWarning)).toBeNull()
    await user.click(screen.getByRole('button', { name: 'Back' }))
    const diagnosis = screen.getByLabelText<HTMLTextAreaElement>('Diagnosis')
    await user.type(diagnosis, ' of the left paw')
    await user.click(screen.getByRole('button', { name: 'Move to On hold' }))
    expect(screen.getByText(lossWarning)).toBeDefined()
    await user.click(screen.getByRole('button', { name: 'Back' }))

    expect(diagnosis.value).toBe('Sprain of the left paw')
    expect(api.requests.some((r) => r.method !== 'GET')).toBe(false)

    await user.click(screen.getByRole('button', { name: 'Move to On hold' }))
    await user.type(screen.getByLabelText('Reason'), 'Blood test')
    await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Move to On hold' }))

    await waitFor(() => expect(shownStatus()).toBe('On hold'))
    expect(api.requests.filter((r) => r.method !== 'GET').map((r) => r.body)).toEqual([
      { to: 'OnHold', reason: 'Blood test' },
    ])
  })

  it('is read-only after a confirmed status change, also when the last save was refused', async () => {
    let stored: Appointment = { ...recorded, availableTransitions: [{ to: 'Ready', requiresReason: false }] }
    signedInAs('Veterinarian', {
      'GET /api/appointments/appointment-1': () => json(stored),
      [savePath]: () => problem(400, { errors: { weight: ['Weight can have at most 3 decimal places.'] } }),
      [transitionsPath]: () =>
        json((stored = { ...stored, status: 'Ready', canEditMedicalRecord: false, availableTransitions: [] })),
    })
    const { user } = renderApp('/appointments/appointment-1')
    await user.type(await screen.findByLabelText('Weight in kg'), '99')
    await user.click(screen.getByRole('button', { name: 'Save medical record' }))
    await screen.findByText('Weight can have at most 3 decimal places.')

    await user.click(screen.getByRole('button', { name: 'Move to Ready' }))
    await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Move to Ready' }))

    await waitFor(() => expect(section().queryByRole('textbox')).toBeNull())
    expect(shownFields()[0]).toBe('4.25 kg')
  })

  it('keeps text left from a refused save, without a warning, when the appointment returns to In progress', async () => {
    let stored = recorded
    signedInAs('Veterinarian', {
      'GET /api/appointments/appointment-1': () => json(stored),
      [savePath]: () => {
        stored = {
          ...recorded,
          status: 'OnHold',
          canEditMedicalRecord: false,
          availableTransitions: [{ to: 'InProgress', requiresReason: false }],
        }
        return problem(409, { detail: 'Refused.' })
      },
      [transitionsPath]: () => json((stored = recorded)),
    })
    const { user } = renderApp('/appointments/appointment-1')
    await user.type(await screen.findByLabelText('Diagnosis'), ' of the left paw')
    await user.click(screen.getByRole('button', { name: 'Save medical record' }))

    await user.click(await screen.findByRole('button', { name: 'Move to In progress' }))

    await waitFor(() => expect(shownStatus()).toBe('In progress'))
    expect(screen.getByLabelText<HTMLTextAreaElement>('Diagnosis').value).toBe('Sprain of the left paw')
  })

  it('shows the message of the server next to the weight, also for text that is not a number', async () => {
    const message = 'Enter a weight in kilograms above zero, such as 4.25.'
    const api = signedInAs('Veterinarian', {
      'GET /api/appointments/appointment-1': () => json(recorded),
      [savePath]: () => problem(400, { errors: { weight: [message] } }),
    })
    const { user } = renderApp('/appointments/appointment-1')

    const weight = await screen.findByLabelText<HTMLInputElement>('Weight in kg')
    await user.clear(weight)
    await user.type(weight, '4,5')
    await user.click(screen.getByRole('button', { name: 'Save medical record' }))

    expect(await screen.findByText(message)).toBeDefined()
    expect(weight.getAttribute('aria-invalid')).toBe('true')
    expect(weight.value).toBe('4,5')
    // Not null, which would remove the stored weight.
    expect(api.requests.find((r) => r.method === 'PUT')?.body).toMatchObject({ weight: 0 })
  })

  it('keeps the entered text after a 409 caused by a change of somebody else', async () => {
    const refused = 'The medical record can be changed only while the appointment is in progress.'
    let stored = recorded
    signedInAs('Veterinarian', {
      'GET /api/appointments/appointment-1': () => json(stored),
      [savePath]: () => {
        stored = { ...recorded, status: 'CheckedIn', canEditMedicalRecord: false }
        return problem(409, { detail: refused })
      },
    })
    const { user } = renderApp('/appointments/appointment-1')

    await user.type(await screen.findByLabelText('Diagnosis'), ' of the left paw')
    await user.click(screen.getByRole('button', { name: 'Save medical record' }))

    await waitFor(() => expect(shownStatus()).toBe('Checked in'))
    expect(screen.getByRole('alert').textContent).toBe(refused)
    expect(screen.getByLabelText<HTMLTextAreaElement>('Diagnosis').value).toBe('Sprain of the left paw')
  })
})

describe('line items', () => {
  const itemsPath = '/api/appointments/appointment-1/line-items'
  const service = {
    id: 'service-1',
    code: 'EXAM',
    name: 'Examination',
    category: 'Examination',
    durationMinutes: 30,
    price: 150,
    isActive: true,
  }
  const medication = {
    id: 'medication-1',
    sku: 'AMX',
    name: 'Amoxicillin',
    dosageForm: 'Tablet',
    purchasePrice: 10,
    salePrice: 25.5,
    isActive: true,
  }
  const tablets: LineItem = {
    id: 'item-1',
    serviceId: null,
    medicationId: 'medication-1',
    code: 'AMX',
    name: 'Amoxicillin',
    quantity: 1.5,
    unitPrice: 25.5,
    // Not what the quantity and price give, so that a value calculated in the browser would be noticed.
    amount: 38.26,
    performerId: 'vet-1',
    performerName: 'Dana Kim',
  }
  const editable: Appointment = { ...inStatus('InProgress'), canEditMedicalRecord: true }

  const priceList: Routes = {
    'GET /api/services': () => json([service, { ...service, id: 'service-2', name: 'Old service', isActive: false }]),
    'GET /api/medications': () => json([medication]),
  }

  function section() {
    return within(screen.getByRole('region', { name: 'Services and medications' }))
  }

  // The total stands with the balance in the side column.
  function totals() {
    return within(screen.getByRole('region', { name: 'Payments' }))
  }

  // AC-7, BR-8
  it('adds an item with a fractional quantity, shows the total of the server and removes it', async () => {
    let stored = editable
    const api = signedInAs('Veterinarian', {
      ...priceList,
      'GET /api/appointments/appointment-1': () => json(stored),
      [`POST ${itemsPath}`]: () => json((stored = { ...editable, lineItems: [tablets], total: 38.26 })),
      [`DELETE ${itemsPath}/item-1`]: () => json((stored = editable)),
    })
    const { user } = renderApp('/appointments/appointment-1')
    const select = await screen.findByLabelText('Service or medication')
    expect(totals().getByText('Total: 0.00')).toBeDefined()
    expect(screen.queryByRole('option', { name: /Old service/ })).toBeNull()

    await user.selectOptions(select, 'medication:medication-1')
    await user.clear(screen.getByLabelText('Quantity'))
    await user.type(screen.getByLabelText('Quantity'), '1.5')
    await user.click(screen.getByRole('button', { name: 'Add item' }))

    expect(await totals().findByText('Total: 38.26')).toBeDefined()
    expect(section().getByRole('row', { name: /Amoxicillin \(AMX\).*25\.50.*38\.26.*Dana Kim/ })).toBeDefined()
    expect(api.requests.find((r) => r.method === 'POST')?.body).toEqual({
      serviceId: null,
      medicationId: 'medication-1',
      quantity: 1.5,
    })

    await user.click(section().getByRole('button', { name: 'Remove Amoxicillin' }))
    expect(api.requests.some((r) => r.method === 'DELETE')).toBe(false)
    await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Remove item' }))

    expect(await totals().findByText('Total: 0.00')).toBeDefined()
    expect(section().getByText('No services or medications are added.')).toBeDefined()
    expect(screen.queryByRole('dialog')).toBeNull()
  })

  it('changes the quantity of an item and shows the message of the server next to it', async () => {
    let stored: Appointment = { ...editable, lineItems: [tablets], total: 38.26 }
    const message = 'Quantity can have at most 2 decimal places.'
    const api = signedInAs('Veterinarian', {
      ...priceList,
      'GET /api/appointments/appointment-1': () => json(stored),
      [`PUT ${itemsPath}/item-1`]: ({ body }) =>
        (body as { quantity: number }).quantity === 2
          ? json((stored = { ...stored, lineItems: [{ ...tablets, quantity: 2, amount: 51 }], total: 51 }))
          : problem(400, { errors: { quantity: [message] } }),
    })
    const { user } = renderApp('/appointments/appointment-1')
    const quantity = await screen.findByLabelText('Quantity of Amoxicillin')

    await user.clear(quantity)
    await user.type(quantity, '1.005')
    await user.click(screen.getByRole('button', { name: 'Save quantity of Amoxicillin' }))
    expect(await screen.findByText(message)).toBeDefined()
    expect(quantity.getAttribute('aria-invalid')).toBe('true')

    await user.clear(quantity)
    await user.type(quantity, '2')
    await user.click(screen.getByRole('button', { name: 'Save quantity of Amoxicillin' }))

    expect(await totals().findByText('Total: 51.00')).toBeDefined()
    expect(screen.queryByText(message)).toBeNull()
    expect(api.requests.filter((r) => r.method === 'PUT').map((r) => r.body)).toEqual([
      { quantity: 1.005 },
      { quantity: 2 },
    ])
  })

  it('shows why the server refused to add an item', async () => {
    const refused = 'The service is deactivated and cannot be added.'
    signedInAs('Veterinarian', {
      ...priceList,
      'GET /api/appointments/appointment-1': () => json(editable),
      [`POST ${itemsPath}`]: () => problem(409, { detail: refused }),
    })
    const { user } = renderApp('/appointments/appointment-1')

    await user.selectOptions(await screen.findByLabelText('Service or medication'), 'service:service-1')
    await user.click(screen.getByRole('button', { name: 'Add item' }))

    expect((await section().findByRole('alert')).textContent).toBe(refused)
    expect(totals().getByText('Total: 0.00')).toBeDefined()
  })

  // BR-6
  it.each(['Administrator', 'Veterinarian'])('is read-only for this %s when editing is not allowed', async (role) => {
    signedInAs(role, {
      'GET /api/appointments/appointment-1': () => json({ ...visit, lineItems: [tablets], total: 38.26 }),
    })
    renderApp('/appointments/appointment-1')

    expect(await screen.findByRole('row', { name: /Amoxicillin.*1\.5.*38\.26/ })).toBeDefined()
    expect(totals().getByText('Total: 38.26')).toBeDefined()
    expect(section().queryByRole('button')).toBeNull()
    expect(section().queryByRole('textbox')).toBeNull()
    expect(section().queryByRole('combobox')).toBeNull()
  })
})

describe('prescriptions', () => {
  const path = '/api/appointments/appointment-1/prescriptions'
  const medication = {
    id: 'medication-1',
    sku: 'AMX',
    name: 'Amoxicillin',
    dosageForm: 'Tablet',
    purchasePrice: 10,
    salePrice: 25.5,
    isActive: true,
  }
  const prescribed: Prescription = {
    id: 'prescription-1',
    medicationId: 'medication-1',
    medicationName: 'Amoxicillin',
    dosageForm: 'Tablet',
    dosage: '1 tablet',
    frequency: 'twice a day',
    durationDays: 5,
  }
  const editable: Appointment = { ...inStatus('InProgress'), canEditMedicalRecord: true }
  const priceList: Routes = {
    'GET /api/services': () => json([]),
    'GET /api/medications': () => json([medication, { ...medication, id: 'medication-2', name: 'Old drug', isActive: false }]),
  }

  function section() {
    return within(screen.getByRole('region', { name: 'Prescriptions' }))
  }

  function dialog() {
    return within(screen.getByRole('dialog'))
  }

  // BR-6, BR-17
  it('adds, changes and removes a prescription', async () => {
    let stored = editable
    const changed = { ...prescribed, dosage: '2 tablets', durationDays: 7 }
    const api = signedInAs('Veterinarian', {
      ...priceList,
      'GET /api/appointments/appointment-1': () => json(stored),
      [`POST ${path}`]: () => json((stored = { ...editable, prescriptions: [prescribed] })),
      [`PUT ${path}/prescription-1`]: () => json((stored = { ...editable, prescriptions: [changed] })),
      [`DELETE ${path}/prescription-1`]: () => json((stored = editable)),
    })
    const { user } = renderApp('/appointments/appointment-1')
    const select = await screen.findByLabelText('Medication')
    expect(section().getByText('Nothing is prescribed.')).toBeDefined()
    expect(section().queryByRole('option', { name: /Old drug/ })).toBeNull()

    await user.selectOptions(select, 'medication-1')
    await user.type(section().getByLabelText('Dosage'), '1 tablet')
    await user.type(section().getByLabelText('Frequency'), 'twice a day')
    await user.type(section().getByLabelText('Course duration in days'), '5')
    await user.click(section().getByRole('button', { name: 'Add prescription' }))

    expect(await section().findByRole('row', { name: /Amoxicillin, Tablet 1 tablet twice a day 5/ })).toBeDefined()
    expect(api.requests.find((r) => r.method === 'POST')?.body).toEqual({
      medicationId: 'medication-1',
      dosage: '1 tablet',
      frequency: 'twice a day',
      durationDays: 5,
    })

    await user.click(section().getByRole('button', { name: 'Edit prescription of Amoxicillin' }))
    expect(dialog().queryByLabelText('Medication')).toBeNull()
    await user.clear(dialog().getByLabelText('Dosage'))
    await user.type(dialog().getByLabelText('Dosage'), '2 tablets')
    await user.clear(dialog().getByLabelText('Course duration in days'))
    await user.type(dialog().getByLabelText('Course duration in days'), '7')
    await user.click(dialog().getByRole('button', { name: 'Save prescription' }))

    expect(await section().findByRole('row', { name: /2 tablets twice a day 7/ })).toBeDefined()
    expect(screen.queryByRole('dialog')).toBeNull()
    expect(api.requests.find((r) => r.method === 'PUT')?.body).toEqual({
      dosage: '2 tablets',
      frequency: 'twice a day',
      durationDays: 7,
    })

    await user.click(section().getByRole('button', { name: 'Remove prescription of Amoxicillin' }))
    expect(api.requests.some((r) => r.method === 'DELETE')).toBe(false)
    await user.click(dialog().getByRole('button', { name: 'Remove prescription' }))

    expect(await section().findByText('Nothing is prescribed.')).toBeDefined()
    expect(screen.queryByRole('dialog')).toBeNull()
  })

  it('shows the messages of the server next to the fields and keeps the entered text', async () => {
    const message = 'Enter the course duration as a whole number of days above zero.'
    const api = signedInAs('Veterinarian', {
      ...priceList,
      'GET /api/appointments/appointment-1': () => json({ ...editable, prescriptions: [prescribed] }),
      [`POST ${path}`]: () => problem(400, { errors: { durationDays: [message] } }),
      [`PUT ${path}/prescription-1`]: () => problem(400, { errors: { dosage: ['Dosage is required.'] } }),
    })
    const { user } = renderApp('/appointments/appointment-1')
    await screen.findByLabelText('Medication')

    await user.type(section().getByLabelText('Dosage'), '1 ml')
    await user.type(section().getByLabelText('Course duration in days'), '1.5')
    await user.click(section().getByRole('button', { name: 'Add prescription' }))

    expect(await section().findByText(message)).toBeDefined()
    expect(section().getByLabelText('Course duration in days').getAttribute('aria-invalid')).toBe('true')
    expect(section().getByLabelText('Dosage')).toHaveProperty('value', '1 ml')
    // A text that is not a whole number is not turned into another number.
    expect(api.requests.find((r) => r.method === 'POST')?.body).toMatchObject({
      medicationId: null,
      durationDays: null,
    })

    await user.click(section().getByRole('button', { name: 'Edit prescription of Amoxicillin' }))
    await user.clear(dialog().getByLabelText('Dosage'))
    await user.click(dialog().getByRole('button', { name: 'Save prescription' }))

    expect(await dialog().findByText('Dosage is required.')).toBeDefined()
    await user.click(dialog().getByRole('button', { name: 'Back' }))
    expect(screen.queryByRole('dialog')).toBeNull()
  })

  it('shows why the server refused to add a prescription', async () => {
    const refused = 'The medication is deactivated and cannot be prescribed.'
    signedInAs('Veterinarian', {
      ...priceList,
      'GET /api/appointments/appointment-1': () => json(editable),
      [`POST ${path}`]: () => problem(409, { detail: refused }),
    })
    const { user } = renderApp('/appointments/appointment-1')

    await user.selectOptions(await screen.findByLabelText('Medication'), 'medication-1')
    await user.click(section().getByRole('button', { name: 'Add prescription' }))

    expect((await section().findByRole('alert')).textContent).toBe(refused)
  })

  // BR-6
  it.each(['Administrator', 'Veterinarian'])('is read-only for this %s when editing is not allowed', async (role) => {
    signedInAs(role, {
      'GET /api/appointments/appointment-1': () => json({ ...visit, prescriptions: [prescribed] }),
    })
    renderApp('/appointments/appointment-1')

    expect(await screen.findByRole('row', { name: /Amoxicillin, Tablet 1 tablet/ })).toBeDefined()
    expect(section().queryByRole('button')).toBeNull()
    expect(section().queryByRole('textbox')).toBeNull()
    expect(section().queryByRole('combobox')).toBeNull()
  })
})

describe('payments', () => {
  const paymentsPath = 'POST /api/appointments/appointment-1/payments'
  const payment: Payment = {
    id: 'payment-1',
    amount: 100,
    date: '2030-01-08T06:30:00+00:00',
    recordedById: 'admin-1',
    recordedByName: 'Sam Fox',
  }
  // The balance is not what total and payments give, so that a value calculated in the browser would be noticed.
  const ready: Appointment = { ...inStatus('Ready'), total: 201, balance: 201, canRecordPayment: true }
  const partlyPaid: Appointment = { ...ready, payments: [payment], balance: 101.5 }

  function section() {
    return within(screen.getByRole('region', { name: 'Payments' }))
  }

  function dialog() {
    return within(screen.getByRole('dialog', { name: 'Record payment' }))
  }

  async function confirmPayment(user: ReturnType<typeof renderApp>['user']) {
    await user.click(dialog().getByRole('button', { name: 'Record payment' }))
  }

  it('asks before recording a payment, and "Back" sends no request and keeps the amount', async () => {
    const api = signedInAs('Administrator', { 'GET /api/appointments/appointment-1': () => json(ready) })
    const { user } = renderApp('/appointments/appointment-1')
    const amount = await screen.findByLabelText<HTMLInputElement>('Payment amount')

    await user.type(amount, '100')
    await user.click(section().getByRole('button', { name: 'Record payment' }))
    expect(dialog().getByText('Amount: 100.00')).toBeDefined()
    expect(dialog().getByText('A payment cannot be changed or deleted.')).toBeDefined()
    await user.click(dialog().getByRole('button', { name: 'Back' }))

    expect(screen.queryByRole('dialog')).toBeNull()
    expect(amount.value).toBe('100')
    expect(api.requests.some((r) => r.method === 'POST')).toBe(false)
  })

  it('sends exactly one request when the payment is confirmed', async () => {
    let stored = ready
    const api = signedInAs('Administrator', {
      'GET /api/appointments/appointment-1': () => json(stored),
      [paymentsPath]: () => json((stored = partlyPaid)),
    })
    const { user } = renderApp('/appointments/appointment-1')

    await user.type(await screen.findByLabelText('Payment amount'), '100')
    await user.click(section().getByRole('button', { name: 'Record payment' }))
    expect(api.requests.some((r) => r.method === 'POST')).toBe(false)
    await user.dblClick(dialog().getByRole('button', { name: 'Record payment' }))

    expect(await section().findByText('Balance: 101.50')).toBeDefined()
    expect(screen.queryByRole('dialog')).toBeNull()
    expect(api.requests.filter((r) => r.method === 'POST').map((r) => r.body)).toEqual([{ amount: 100 }])
  })

  // AC-7, BR-11
  it('records a payment and shows it with the balance of the server', async () => {
    let stored = ready
    const api = signedInAs('Administrator', {
      'GET /api/appointments/appointment-1': () => json(stored),
      [paymentsPath]: () => json((stored = partlyPaid)),
    })
    const { user } = renderApp('/appointments/appointment-1')
    const amount = await screen.findByLabelText<HTMLInputElement>('Payment amount')
    expect(section().getByText('Balance: 201.00')).toBeDefined()
    expect(section().getByText('No payments are recorded.')).toBeDefined()

    await user.type(amount, '100.00')
    await user.click(section().getByRole('button', { name: 'Record payment' }))
    await confirmPayment(user)

    expect(await section().findByText('Balance: 101.50')).toBeDefined()
    expect(section().getByRole('row', { name: '8 Jan 2030, 11:30 100.00 Sam Fox' })).toBeDefined()
    expect(amount.value).toBe('')
    expect(api.requests.find((r) => r.method === 'POST')?.body).toEqual({ amount: 100 })
  })

  it('shows the message of a wrong amount next to the field and why an amount over the balance is refused', async () => {
    const invalid = 'Enter an amount above zero, such as 100.00.'
    const tooMuch = 'The amount is larger than the balance of 101.00.'
    signedInAs('Administrator', {
      'GET /api/appointments/appointment-1': () => json(partlyPaid),
      [paymentsPath]: ({ body }) =>
        (body as { amount: number }).amount === 0
          ? problem(400, { errors: { amount: [invalid] } })
          : problem(409, { detail: tooMuch }),
    })
    const { user } = renderApp('/appointments/appointment-1')
    const amount = await screen.findByLabelText<HTMLInputElement>('Payment amount')

    await user.type(amount, '0')
    await user.click(section().getByRole('button', { name: 'Record payment' }))
    await confirmPayment(user)
    expect(await section().findByText(invalid)).toBeDefined()
    expect(amount.getAttribute('aria-invalid')).toBe('true')

    await user.clear(amount)
    await user.type(amount, '101.01')
    await user.click(section().getByRole('button', { name: 'Record payment' }))
    await confirmPayment(user)

    expect((await section().findByRole('alert')).textContent).toBe(tooMuch)
    expect(amount.value).toBe('101.01')
  })

  it.each(['Administrator', 'Veterinarian'])('has no form for this %s when the server does not allow it', async (role) => {
    signedInAs(role, {
      'GET /api/appointments/appointment-1': () => json({ ...partlyPaid, canRecordPayment: false }),
    })
    renderApp('/appointments/appointment-1')

    expect(await screen.findByRole('row', { name: /100\.00 Sam Fox/ })).toBeDefined()
    expect(section().getByText('Balance: 101.50')).toBeDefined()
    expect(screen.queryByLabelText('Payment amount')).toBeNull()
    expect(screen.queryByRole('button', { name: 'Record payment' })).toBeNull()
  })

  // AC-3: the server is faked; it offers each next status.
  it('takes a ready appointment through payment, Paid and Closed', async () => {
    let stored: Appointment = { ...ready, availableTransitions: [{ to: 'Paid', requiresReason: false }] }
    signedInAs('Administrator', {
      'GET /api/appointments/appointment-1': () => json(stored),
      [paymentsPath]: () =>
        json((stored = { ...stored, payments: [{ ...payment, amount: 201 }], balance: 0, canRecordPayment: false })),
      [transitionsPath]: ({ body }) => {
        const to = (body as { to: AppointmentStatus }).to
        const next: Appointment['availableTransitions'] = to === 'Paid' ? [{ to: 'Closed', requiresReason: false }] : []
        return json((stored = { ...stored, status: to, availableTransitions: next }))
      },
    })
    const { user } = renderApp('/appointments/appointment-1')

    await user.type(await screen.findByLabelText('Payment amount'), '201')
    await user.click(screen.getByRole('button', { name: 'Record payment' }))
    await confirmPayment(user)
    expect(await section().findByText('Balance: 0.00')).toBeDefined()

    await user.click(screen.getByRole('button', { name: 'Move to Paid' }))
    await user.click(await screen.findByRole('button', { name: 'Move to Closed' }))
    await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Move to Closed' }))

    await waitFor(() => expect(shownStatus()).toBe('Closed'))
  })
})

describe('audit log', () => {
  const booked: AuditEntry = {
    id: 1,
    userId: 'user-1',
    userName: 'Sam Fox',
    time: '2030-01-07T20:15:00+00:00',
    action: 'Booked',
    oldValue: null,
    newValue: 'Scheduled',
    reason: null,
  }

  function auditRows() {
    return within(screen.getByRole('table', { name: 'Audit log' }))
      .getAllByRole('row')
      .slice(1)
      .map((row) =>
        within(row)
          .getAllByRole('cell')
          .map((cell) => cell.textContent),
      )
  }

  // AC-6
  it('shows an administrator the entries in clinic time, and a rollback right after it is made', async () => {
    let stored = inStatus('CheckedIn', ['Scheduled', true])
    let entries = [booked]
    signedInAs('Administrator', {
      'GET /api/appointments/appointment-1': () => json(stored),
      'GET /api/appointments/appointment-1/audit': () => json(entries),
      [transitionsPath]: () => {
        stored = inStatus('Scheduled')
        entries = [
          booked,
          {
            ...booked,
            id: 2,
            time: '2030-01-08T04:50:00+00:00',
            action: 'StatusChanged',
            oldValue: 'CheckedIn',
            newValue: 'Scheduled',
            reason: 'Wrong pet',
          },
        ]
        return json(stored)
      },
    })
    const { user } = renderApp('/appointments/appointment-1')
    await screen.findByRole('table', { name: 'Audit log' })
    expect(auditRows()).toEqual([['8 Jan 2030, 01:15', 'Sam Fox', 'Booked', '', 'Scheduled', '']])

    await user.click(screen.getByRole('button', { name: 'Move to Scheduled' }))
    await user.type(screen.getByLabelText('Reason'), 'Wrong pet')
    await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Move to Scheduled' }))

    await waitFor(() => expect(auditRows()).toHaveLength(2))
    expect(auditRows()[1]).toEqual([
      '8 Jan 2030, 09:50',
      'Sam Fox',
      'Status changed',
      'Checked in',
      'Scheduled',
      'Wrong pet',
    ])
  })

  // A5
  it('is absent and not requested for a veterinarian', async () => {
    const api = signedInAs('Veterinarian', {
      'GET /api/appointments/appointment-1': () => json(inStatus('CheckedIn', ['InProgress', false])),
      'GET /api/appointments/appointment-1/audit': () => json([booked]),
    })
    renderApp('/appointments/appointment-1')

    expect(await screen.findByRole('button', { name: 'Move to In progress' })).toBeDefined()
    expect(screen.queryByRole('heading', { name: 'Audit log' })).toBeNull()
    expect(api.requests.some((r) => r.path.endsWith('/audit'))).toBe(false)
  })

  it('shows a failure with a way to try again, and says when nothing is recorded', async () => {
    let available = false
    signedInAs('Administrator', {
      'GET /api/appointments/appointment-1': () => json(visit),
      'GET /api/appointments/appointment-1/audit': () => (available ? json([]) : problem(403, { detail: 'Refused.' })),
    })
    const { user } = renderApp('/appointments/appointment-1')
    expect((await screen.findByRole('alert')).textContent).toBe('Refused.')

    available = true
    await user.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByText('No changes are recorded.')).toBeDefined()
  })

  // T1, T2, T6 and T7, with a server that keeps the appointment between the two users.
  it('shows the administrator what they and the veterinarian did', async () => {
    let role = 'Administrator'
    let status: AppointmentStatus = 'Scheduled'
    const entries: AuditEntry[] = []
    const offered: Record<string, [AppointmentStatus, boolean][]> = {
      'Administrator Scheduled': [['CheckedIn', false]],
      'Veterinarian CheckedIn': [['InProgress', false]],
      'Veterinarian InProgress': [['OnHold', true]],
      'Veterinarian OnHold': [['InProgress', false]],
    }
    const current = () => inStatus(status, ...(offered[`${role} ${status}`] ?? []))
    signedInAs(role, {
      'GET /api/auth/me': () =>
        json({ id: role, email: 'me@vetclinic.local', role, employeeId: role, timeZone: 'Asia/Tashkent' }),
      'POST /api/auth/login': ({ body }) => {
        role = JSON.stringify(body).includes('vet@') ? 'Veterinarian' : 'Administrator'
        return json({ accessToken: role, expiresAt: '2030-01-08T12:00:00+00:00' })
      },
      'GET /api/appointments': () => list([current()])(),
      'GET /api/appointments/appointment-1': () => json(current()),
      'GET /api/appointments/appointment-1/audit': () => json(entries),
      [transitionsPath]: ({ body }) => {
        const { to, reason } = body as { to: AppointmentStatus; reason: string | null }
        entries.push({
          ...booked,
          id: entries.length + 1,
          userName: role === 'Administrator' ? 'Sam Fox' : 'Dana Kim',
          action: 'StatusChanged',
          oldValue: status,
          newValue: to,
          reason,
        })
        status = to
        return json(current())
      },
    })
    const { user } = renderApp('/appointments/appointment-1')

    async function signInAgain(email: string) {
      await user.click(screen.getByRole('button', { name: 'Sign out' }))
      await user.type(await screen.findByLabelText('Email'), email)
      await user.type(screen.getByLabelText('Password'), 'a password')
      await user.click(screen.getByRole('button', { name: 'Sign in' }))
      await user.click(await screen.findByRole('link', { name: 'Appointments' }))
      await user.click(await screen.findByRole('link', { name: '8 Jan 2030, 10:00' }))
    }

    await user.click(await screen.findByRole('button', { name: 'Move to Checked in' }))
    await waitFor(() => expect(shownStatus()).toBe('Checked in'))

    await signInAgain('vet@vetclinic.local')
    await user.click(await screen.findByRole('button', { name: 'Move to In progress' }))
    await user.click(await screen.findByRole('button', { name: 'Move to On hold' }))
    await user.type(screen.getByLabelText('Reason'), 'Waiting for the blood test')
    await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Move to On hold' }))
    await user.click(await screen.findByRole('button', { name: 'Move to In progress' }))
    await waitFor(() => expect(shownStatus()).toBe('In progress'))

    await signInAgain('admin@vetclinic.local')
    await screen.findByRole('table', { name: 'Audit log' })
    expect(auditRows().map((cells) => cells.slice(1))).toEqual([
      ['Sam Fox', 'Status changed', 'Scheduled', 'Checked in', ''],
      ['Dana Kim', 'Status changed', 'Checked in', 'In progress', ''],
      ['Dana Kim', 'Status changed', 'In progress', 'On hold', 'Waiting for the blood test'],
      ['Dana Kim', 'Status changed', 'On hold', 'In progress', ''],
    ])
  })
})
