import { render, screen, waitFor } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { useKeepFocus } from './useKeepFocus'

interface PageProps {
  disabled?: boolean
  asking?: boolean
  saved?: boolean
}

function Page({ disabled, asking, saved }: PageProps) {
  useKeepFocus()

  return (
    <main>
      <h1>Title</h1>
      <div data-focus-scope>{asking ? <button type="button">Yes</button> : <a href="/x">Ask</a>}</div>
      {!saved && (
        <button type="button" disabled={disabled}>
          Save
        </button>
      )}
    </main>
  )
}

const focused = () => document.activeElement?.textContent

describe('keeping the focus', () => {
  it('returns to a button that was disabled for a while', async () => {
    const { rerender } = render(<Page />)
    const save = screen.getByRole('button', { name: 'Save' })
    save.focus()

    rerender(<Page disabled />)
    // jsdom, unlike a browser, leaves the focus on a disabled button.
    save.blur()
    // The change is seen a moment later.
    await Promise.resolve()
    rerender(<Page />)

    await waitFor(() => expect(document.activeElement).toBe(save))
  })

  it('moves to the control that replaces the focused one in its scope', async () => {
    const { rerender } = render(<Page asking />)
    screen.getByRole('button', { name: 'Yes' }).focus()

    rerender(<Page />)

    await waitFor(() => expect(focused()).toBe('Ask'))
  })

  it('moves to the page heading when the focused control is gone', async () => {
    const { rerender } = render(<Page />)
    screen.getByRole('button', { name: 'Save' }).focus()

    rerender(<Page saved />)

    await waitFor(() => expect(focused()).toBe('Title'))
  })
})
