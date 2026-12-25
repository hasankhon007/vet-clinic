import { screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it } from 'vitest'
import { startSession } from '../../shared/api/session'
import { fakeApi, json, problem } from '../../test/fakeApi'
import { renderApp } from '../../test/renderApp'
import type { Medication, Service } from './api'

const service: Service = {
  id: 'item-1',
  code: 'VAC-1',
  name: 'Rabies vaccination',
  category: 'Vaccination',
  durationMinutes: 15,
  price: 25.5,
  isActive: true,
}
const medication: Medication = {
  id: 'item-1',
  sku: 'AMX-250',
  name: 'Amoxicillin',
  dosageForm: 'Tablet',
  purchasePrice: 4.1,
  salePrice: 7.25,
  isActive: true,
}

type Routes = Parameters<typeof fakeApi>[0]
type User = ReturnType<typeof renderApp>['user']

function signedInAs(role: string, routes: Routes = {}) {
  return fakeApi({
    'GET /api/auth/me': () => json({ id: 'user-1', email: 'me@vetclinic.local', role, employeeId: 'employee-9' }),
    ...routes,
  })
}

// Both price lists behave in the same way and differ in their fields.
const priceLists = [
  {
    path: '/services',
    title: 'Services',
    noun: 'service',
    item: service,
    cells: ['VAC-1', 'Vaccination', '15 min', '25.50'],
    fill: async (user: User) => {
      await user.type(await screen.findByLabelText('Code'), 'VAC-1')
      await user.type(screen.getByLabelText('Name'), 'Rabies vaccination')
      await user.selectOptions(screen.getByLabelText('Category'), 'Vaccination')
      await user.type(screen.getByLabelText('Duration in minutes'), '15')
      await user.type(screen.getByLabelText('Price'), '25.50')
    },
    sent: { code: 'VAC-1', name: 'Rabies vaccination', category: 'Vaccination', durationMinutes: 15, price: 25.5 },
    filled: {
      Code: 'VAC-1',
      Name: 'Rabies vaccination',
      Category: 'Vaccination',
      'Duration in minutes': '15',
      Price: '25.50',
    },
    priceLabel: 'Price',
    priceField: 'price',
    conflict: 'This code belongs to another service.',
  },
  {
    path: '/medications',
    title: 'Medications',
    noun: 'medication',
    item: medication,
    cells: ['AMX-250', 'Tablet', '4.10', '7.25'],
    fill: async (user: User) => {
      await user.type(await screen.findByLabelText('SKU'), 'AMX-250')
      await user.type(screen.getByLabelText('Name'), 'Amoxicillin')
      await user.type(screen.getByLabelText('Dosage form'), 'Tablet')
      await user.type(screen.getByLabelText('Purchase price'), '4.10')
      await user.type(screen.getByLabelText('Sale price'), '7.25')
    },
    sent: { sku: 'AMX-250', name: 'Amoxicillin', dosageForm: 'Tablet', purchasePrice: 4.1, salePrice: 7.25 },
    filled: {
      SKU: 'AMX-250',
      Name: 'Amoxicillin',
      'Dosage form': 'Tablet',
      'Purchase price': '4.10',
      'Sale price': '7.25',
    },
    priceLabel: 'Sale price',
    priceField: 'salePrice',
    conflict: 'This SKU belongs to another medication.',
  },
]

beforeEach(() => startSession('token-1'))

describe.each(priceLists)('$title', ({ path, title, noun, item, cells, fill, sent, filled, priceLabel, priceField, conflict }) => {
  const api = `/api${path}`

  it('lists each item with its data and status', async () => {
    signedInAs('Administrator', {
      [`GET ${api}`]: () => json([item, { ...item, id: 'item-2', name: 'Old one', isActive: false }]),
    })
    renderApp(path)

    const active = await screen.findByRole('row', { name: new RegExp(item.name) })
    for (const text of [...cells, 'Active']) {
      expect(within(active).getByText(text)).toBeDefined()
    }
    expect(within(screen.getByRole('row', { name: /Old one/ })).getByText('Deactivated')).toBeDefined()
  })

  it('says when the list is empty', async () => {
    signedInAs('Administrator', { [`GET ${api}`]: () => json([]) })
    renderApp(path)

    expect(await screen.findByText(`There are no ${title.toLowerCase()} yet.`)).toBeDefined()
  })

  it('shows the message of a failure and can try again', async () => {
    let allowed = false
    signedInAs('Administrator', {
      [`GET ${api}`]: () => (allowed ? json([item]) : problem(403, { detail: 'Refused.' })),
    })
    const { user } = renderApp(path)

    expect((await screen.findByRole('alert')).textContent).toBe('Refused.')
    allowed = true
    await user.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByRole('row', { name: new RegExp(item.name) })).toBeDefined()
  })

  it('creates an item, which then appears in the list', async () => {
    const stored: unknown[] = []
    const { requests } = signedInAs('Administrator', {
      [`GET ${api}`]: () => json(stored),
      [`POST ${api}`]: () => {
        stored.push(item)
        return json(item)
      },
    })
    const { user } = renderApp(path)

    await user.click(await screen.findByRole('link', { name: `New ${noun}` }))
    await fill(user)
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('row', { name: new RegExp(item.name) })).toBeDefined()
    expect(requests.find((r) => r.method === 'POST')?.body).toEqual(sent)
  })

  it('shows the validation errors of the server and keeps what was entered', async () => {
    const { requests } = signedInAs('Administrator', {
      [`POST ${api}`]: () => problem(400, { errors: { [priceField]: ['It must be a number.'] } }),
    })
    const { user } = renderApp(`${path}/new`)

    await user.type(await screen.findByLabelText(priceLabel), '10,50')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    const field = await screen.findByRole<HTMLInputElement>('textbox', {
      name: priceLabel,
      description: 'It must be a number.',
    })
    expect(field.value).toBe('10,50')
    expect(screen.queryByRole('alert')).toBeNull()
    // A text that is not a number is left to the server to refuse.
    expect(requests.find((r) => r.method === 'POST')?.body).toMatchObject({ [priceField]: null })
  })

  it('shows that the code is already used', async () => {
    signedInAs('Administrator', { [`POST ${api}`]: () => problem(409, { detail: conflict }) })
    const { user } = renderApp(`${path}/new`)

    await fill(user)
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect((await screen.findByRole('alert')).textContent).toBe(conflict)
  })

  it('edits an item in a form filled with its values', async () => {
    let stored = item
    const { requests } = signedInAs('Administrator', {
      [`GET ${api}`]: () => json([stored]),
      [`GET ${api}/item-1`]: () => json(stored),
      [`PUT ${api}/item-1`]: () => {
        stored = { ...item, name: 'New Name' }
        return json(stored)
      },
    })
    const { user } = renderApp(path)

    await user.click(await screen.findByRole('link', { name: `Edit ${item.name}` }))
    const name = await screen.findByLabelText('Name')
    for (const [label, value] of Object.entries(filled)) {
      expect(screen.getByLabelText<HTMLInputElement | HTMLSelectElement>(label).value).toBe(value)
    }
    await user.clear(name)
    await user.type(name, 'New Name')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByRole('row', { name: /New Name/ })).toBeDefined()
    expect(requests.find((r) => r.method === 'PUT')?.body).toEqual({ ...sent, name: 'New Name' })
  })

  // BR-17
  it('deactivates an item only after a confirmation, and activates it again', async () => {
    let stored = item
    const { requests } = signedInAs('Administrator', {
      [`GET ${api}`]: () => json([stored]),
      [`POST ${api}/item-1/deactivate`]: () => {
        stored = { ...item, isActive: false }
        return json(stored)
      },
      [`POST ${api}/item-1/activate`]: () => {
        stored = item
        return json(stored)
      },
    })
    const { user } = renderApp(path)

    await user.click(await screen.findByRole('button', { name: `Deactivate ${item.name}` }))
    await user.click(screen.getByRole('button', { name: 'Cancel' }))
    await user.click(screen.getByRole('button', { name: `Deactivate ${item.name}` }))
    expect(screen.getByRole('group', { name: `Deactivate ${item.name}?` })).toBeDefined()
    expect(requests.some((r) => r.method === 'POST')).toBe(false)

    await user.click(screen.getByRole('button', { name: 'Yes, deactivate' }))
    expect(await screen.findByText('Deactivated')).toBeDefined()

    await user.click(await screen.findByRole('button', { name: `Activate ${item.name}` }))
    expect(await screen.findByText('Active')).toBeDefined()
    expect(await screen.findByRole('button', { name: `Deactivate ${item.name}` })).toBeDefined()
  })

  it('shows the message of a refused deactivation and leaves the item active', async () => {
    signedInAs('Administrator', {
      [`GET ${api}`]: () => json([item]),
      [`POST ${api}/item-1/deactivate`]: () => problem(403, { detail: 'Refused.' }),
    })
    const { user } = renderApp(path)

    await user.click(await screen.findByRole('button', { name: `Deactivate ${item.name}` }))
    await user.click(screen.getByRole('button', { name: 'Yes, deactivate' }))

    expect((await screen.findByRole('alert')).textContent).toBe('Refused.')
    expect(screen.getByText('Active')).toBeDefined()
    await waitFor(() => expect(screen.queryByRole('button', { name: 'Yes, deactivate' })).toBeNull())
  })

  // BR-18
  it('is read-only for a veterinarian', async () => {
    signedInAs('Veterinarian', { [`GET ${api}`]: () => json([item]) })
    renderApp(path)

    const row = await screen.findByRole('row', { name: new RegExp(item.name) })
    expect(within(row).queryByRole('link')).toBeNull()
    expect(within(row).queryByRole('button')).toBeNull()
    expect(screen.queryByRole('link', { name: `New ${noun}` })).toBeNull()
  })

  it.each(['new', 'item-1/edit'])('%s is not shown to a veterinarian', async (page) => {
    const { requests } = signedInAs('Veterinarian')
    renderApp(`${path}/${page}`)

    expect(await screen.findByRole('heading', { name: 'Page not found' })).toBeDefined()
    expect(requests.some((r) => r.path.startsWith(api))).toBe(false)
  })
})
