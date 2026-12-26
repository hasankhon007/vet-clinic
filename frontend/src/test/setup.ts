import { cleanup } from '@testing-library/react'
import { afterEach, vi } from 'vitest'
import { endSession } from '../shared/api/session'

// jsdom has no modal dialogs. This opens and closes them and, like a browser, returns the focus only when the dialog
// is still on the page. It does not keep the focus inside.
const focusedBefore = new WeakMap<HTMLDialogElement, Element | null>()
HTMLDialogElement.prototype.showModal = function () {
  focusedBefore.set(this, document.activeElement)
  this.open = true
}
HTMLDialogElement.prototype.close = function () {
  this.open = false
  const element = focusedBefore.get(this)
  if (this.isConnected && element instanceof HTMLElement) {
    element.focus()
  }
}

afterEach(() => {
  cleanup()
  endSession()
  vi.unstubAllGlobals()
})
