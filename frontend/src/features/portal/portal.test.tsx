import { screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it } from 'vitest'
import { startSession } from '../../shared/api/session'
import { fakeApi, json, problem } from '../../test/fakeApi'
import { renderApp } from '../../test/renderApp'
import type { Appointment, AppointmentList } from '../appointments/api'
import type { Owner } from '../owners/api'
import type { Pet, PetHistory } from '../pets/api'

const profile: Owner = {
  id: 'owner-1',
  fullName: 'Ann Lee',
  phone: '+998901234567',
  email: null,
  loginEmail: 'ann@vetclinic.local',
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
  chipNumber: null,
  isDeleted: false,
}

const history: PetHistory = {
  appointments: [
    {
      id: 'visit-1',
      startTime: '2026-01-15T05:00:00Z',
      veterinarianName: 'Vera Vet',
      status: 'Closed',
      diagnosis: 'Healthy',
    },
  ],
  weights: [{ appointmentId: 'visit-1', startTime: '2026-01-15T05:00:00Z', weight: 12.5 }],
  vaccinations: [],
}

// As the server answers a pet owner: nothing may be changed.
const visit: Appointment = {
  id: 'visit-1',
  petId: 'pet-1',
  petName: 'Rex',
  veterinarianId: 'employee-1',
  veterinarianName: 'Vera Vet',
  administratorId: 'employee-2',
  administratorName: 'Adam Admin',
  startTime: '2026-01-15T05:00:00Z',
  durationMinutes: 30,
  endTime: '2026-01-15T05:30:00Z',
  complaint: 'Yearly check',
  weight: 12.5,
  anamnesis: null,
  examinationNotes: null,
  diagnosis: 'Healthy',
  status: 'Closed',
  canBeRescheduled: false,
  canEditMedicalRecord: false,
  availableTransitions: [],
  lineItems: [
    {
      id: 'item-1',
      serviceId: 'service-1',
      medicationId: null,
      code: 'EXAM-7',
      name: 'Examination',
      quantity: 1,
      unitPrice: 150,
      amount: 150,
      performerId: 'employee-1',
      performerName: 'Vera Vet',
    },
  ],
  total: 150,
  prescriptions: [
    {
      id: 'prescription-1',
      medicationId: 'medication-1',
      medicationName: 'Amoxicillin',
      dosageForm: 'tablet',
      dosage: '1 tablet',
      frequency: 'twice a day',
      durationDays: 7,
    },
  ],
  payments: [
    {
      id: 'payment-1',
      amount: 150,
      date: '2026-01-15T06:00:00Z',
      recordedById: 'employee-2',
      recordedByName: 'Adam Admin',
    },
  ],
  balance: 0,
  canRecordPayment: false,
}

function listOf(appointments: Appointment[], page = 1, totalCount = appointments.length): Response {
  const list: AppointmentList = { items: appointments, page, pageSize: 20, totalCount }
  return json(list)
}

type Routes = Parameters<typeof fakeApi>[0]

function signedInAsOwner(routes: Routes = {}) {
  return fakeApi({
    'GET /api/auth/me': () =>
      json({ id: 'user-1', email: 'ann@vetclinic.local', role: 'PetOwner', employeeId: null, timeZone: 'Asia/Tashkent' }),
    'GET /api/owners': () => json([profile]),
    'GET /api/pets': () => json([rex]),
    'GET /api/pets/pet-1': () => json(rex),
    'GET /api/pets/pet-1/history': () => json(history),
    'GET /api/appointments': () => listOf([visit]),
    'GET /api/appointments?page=1&pageSize=100': () => listOf([visit]),
    'GET /api/appointments/visit-1': () => json(visit),
    ...routes,
  })
}

/** Every control and link of the page itself, without the header and the navigation. */
function controlsOfPage() {
  const main = within(screen.getByRole('main'))
  const names = (role: 'button' | 'link') => main.queryAllByRole(role).map((element) => element.textContent)

  return {
    buttons: names('button'),
    links: names('link'),
    fields: ['textbox', 'combobox', 'spinbutton', 'checkbox', 'radio', 'searchbox'].flatMap((role) =>
      main.queryAllByRole(role),
    ),
  }
}

beforeEach(() => startSession('token-1'))

// AC-12: the pages of the pet owner only read.
describe('pet owner pages', () => {
  it('the profile shows the own record without controls', async () => {
    signedInAsOwner()
    renderApp('/my/profile')

    expect(await screen.findByText('Ann Lee')).toBeDefined()
    expect(screen.getByText('+998901234567')).toBeDefined()
    expect(controlsOfPage()).toEqual({ buttons: [], links: [], fields: [] })
  })

  it('the pet list links to the pet page of the owner and has no controls', async () => {
    signedInAsOwner()
    renderApp('/my/pets')

    expect((await screen.findByRole('link', { name: 'Rex' })).getAttribute('href')).toBe('/my/pets/pet-1')
    expect(controlsOfPage()).toEqual({ buttons: [], links: ['Rex'], fields: [] })
  })

  it('the pet page shows the card and history, linking to the appointments of the owner only', async () => {
    signedInAsOwner()
    renderApp('/my/pets/pet-1')

    const appointments = await screen.findByRole('table', { name: 'Appointments' })
    expect(within(appointments).getByRole('row', { name: /Vera Vet Closed Healthy/ })).toBeDefined()
    expect(screen.getByRole('table', { name: 'Weight history' })).toBeDefined()
    expect(screen.getByText('No vaccinations have been recorded.')).toBeDefined()
    expect(screen.getByText('Beagle')).toBeDefined()
    expect(screen.queryByText('Owner')).toBeNull()
    const links = within(screen.getByRole('main')).getAllByRole('link')
    expect(links.map((link) => link.getAttribute('href'))).toEqual([
      '/my/appointments/visit-1',
      '/my/appointments/visit-1',
    ])
    expect(controlsOfPage()).toMatchObject({ buttons: [], fields: [] })
  })

  it('the appointment list links to the appointment page of the owner', async () => {
    signedInAsOwner()
    renderApp('/my/appointments')

    const link = await screen.findByRole('link', { name: '2026-01-15 10:00' })
    expect(link.getAttribute('href')).toBe('/my/appointments/visit-1')
    // Only the buttons to the other pages, which are off with one page.
    expect(controlsOfPage()).toEqual({ buttons: ['Previous', 'Next'], links: ['2026-01-15 10:00'], fields: [] })
  })

  it('the appointment list shows the next page', async () => {
    const later = { ...visit, id: 'visit-2', petName: 'Murka' }
    signedInAsOwner({
      'GET /api/appointments': () => listOf([visit], 1, 21),
      'GET /api/appointments?page=2': () => listOf([later], 2, 21),
    })
    const { user } = renderApp('/my/appointments')

    await user.click(await screen.findByRole('button', { name: 'Next' }))

    expect(await screen.findByRole('row', { name: /Murka/ })).toBeDefined()
  })

  it('the appointment page shows the record, prescriptions and payments without any control', async () => {
    const api = signedInAsOwner()
    renderApp('/my/appointments/visit-1')

    expect(await screen.findByRole('heading', { level: 1, name: 'Appointment of Rex' })).toBeDefined()
    const items = screen.getByRole('table', { name: 'Services and medications' })
    // The name of the item without its price list code.
    expect(within(items).getByRole('cell', { name: 'Examination' })).toBeDefined()
    expect(screen.queryByText(/EXAM-7/)).toBeNull()
    expect(screen.getByRole('row', { name: /Amoxicillin, tablet 1 tablet twice a day 7/ })).toBeDefined()
    expect(screen.getByRole('row', { name: /2026-01-15 11:00 150\.00/ })).toBeDefined()
    expect(screen.getByText('Balance: 0.00')).toBeDefined()
    expect(screen.queryByRole('heading', { name: 'Audit log' })).toBeNull()
    expect(controlsOfPage()).toEqual({ buttons: [], links: ['Rex'], fields: [] })
    expect(screen.getByRole('link', { name: 'Rex' }).getAttribute('href')).toBe('/my/pets/pet-1')
    expect(api.requests.every((request) => request.method === 'GET')).toBe(true)
  })

  // AC-12: the server answers 404 for a record of another owner.
  it.each(['/my/pets/pet-2', '/my/appointments/visit-9'])('%s, which answers 404, shows the not-found page', async (path) => {
    signedInAsOwner({
      'GET /api/pets/pet-2': () => problem(404, { detail: 'There is no such pet.' }),
      'GET /api/appointments/visit-9': () => problem(404, { detail: 'There is no such appointment.' }),
    })
    renderApp(path)

    expect(await screen.findByRole('heading', { name: 'Page not found' })).toBeDefined()
    expect(screen.queryByRole('alert')).toBeNull()
  })

  it.each(['/pets/pet-1', '/appointments/visit-1', '/owners/owner-1'])('the staff page %s is not shown', async (path) => {
    signedInAsOwner()
    renderApp(path)

    expect(await screen.findByRole('heading', { name: 'Page not found' })).toBeDefined()
  })

  it('the payments of all appointments on all pages are listed, the latest first', async () => {
    const later: Appointment = {
      ...visit,
      id: 'visit-2',
      petName: 'Murka',
      payments: [{ ...visit.payments[0], id: 'payment-2', amount: 20.5, date: '2026-02-01T06:00:00Z' }],
    }
    signedInAsOwner({
      'GET /api/appointments?page=1&pageSize=100': () => listOf([visit], 1, 2),
      'GET /api/appointments?page=2&pageSize=100': () => listOf([later], 2, 2),
      'GET /api/appointments/visit-2': () => json(later),
    })
    renderApp('/my/payments')

    await screen.findByRole('table')
    const rows = screen.getAllByRole('row').slice(1)
    expect(rows.map((row) => row.textContent)).toEqual([
      '2026-02-01 11:0020.50MurkaOpen appointment',
      '2026-01-15 11:00150.00RexOpen appointment',
    ])
    expect(controlsOfPage()).toEqual({ buttons: [], links: ['Open appointment', 'Open appointment'], fields: [] })
  })

  it.each([
    ['/my/pets', 'GET /api/pets', () => json([]), 'You have no pets.'],
    ['/my/appointments', 'GET /api/appointments', () => listOf([]), 'You have no appointments.'],
    ['/my/payments', 'GET /api/appointments?page=1&pageSize=100', () => listOf([]), 'You have no payments.'],
  ])('%s without records says so', async (path, route, answer, message) => {
    signedInAsOwner({ [route]: answer })
    renderApp(path)

    expect(await screen.findByText(message)).toBeDefined()
  })

  it.each([
    ['/my/profile', 'GET /api/owners'],
    ['/my/pets', 'GET /api/pets'],
    ['/my/appointments', 'GET /api/appointments'],
    ['/my/payments', 'GET /api/appointments?page=1&pageSize=100'],
  ])('%s shows why loading failed and offers to try again', async (path, route) => {
    signedInAsOwner({ [route]: () => problem(403, { detail: 'Refused.' }) })
    renderApp(path)

    expect((await screen.findByRole('alert')).textContent).toBe('Refused.')
    expect(screen.getByRole('button', { name: 'Try again' })).toBeDefined()
  })
})
