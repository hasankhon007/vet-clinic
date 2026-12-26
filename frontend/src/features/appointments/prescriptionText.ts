import { readWholeNumber } from '../catalog/numbers'
import type { PrescriptionFields } from './api'

/** The entered texts of dosage, frequency and course duration. */
export interface PrescriptionText {
  dosage: string
  frequency: string
  durationDays: string
}

export function toPrescriptionFields({ dosage, frequency, durationDays }: PrescriptionText): PrescriptionFields {
  return { dosage, frequency, durationDays: readWholeNumber(durationDays) }
}
