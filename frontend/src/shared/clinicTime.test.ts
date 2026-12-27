import { describe, expect, it } from 'vitest'
import { formatAge } from './clinicTime'

describe('age', () => {
  // 20:00 UTC on 16 May is already 17 May in the clinic.
  const now = new Date('2026-05-16T20:00:00Z')

  it.each([
    ['2020-05-17', '6 years'],
    ['2020-05-18', '5 years'],
    ['2025-05-17', '1 year'],
    ['2025-05-18', '11 months'],
    ['2026-04-17', '1 month'],
    ['2026-04-18', 'Under 1 month'],
  ])('of a pet born on %s is %s', (dateOfBirth, age) => {
    expect(formatAge(dateOfBirth, 'Asia/Tashkent', now)).toBe(age)
  })
})
