import { cleanup } from '@testing-library/react'
import { afterEach, vi } from 'vitest'
import { endSession } from '../shared/api/session'

afterEach(() => {
  cleanup()
  endSession()
  vi.unstubAllGlobals()
})
