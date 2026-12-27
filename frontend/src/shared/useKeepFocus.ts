import { useEffect } from 'react'

const controls = 'a[href], button:enabled, input:enabled, select:enabled, textarea:enabled'

/**
 * A browser moves the focus to the top of the document when the focused control is removed or disabled, for example
 * after a save. This puts it back: on the same control once it is enabled again, on the first control of the nearest
 * `data-focus-scope`, or else on the heading of the section or page.
 */
export function useKeepFocus() {
  useEffect(() => {
    let last: HTMLElement | null = null
    let ancestors: HTMLElement[] = []
    let path = ''
    let wasDisabled = false

    function remember(event: FocusEvent) {
      last = event.target instanceof HTMLElement ? event.target : null
      ancestors = []
      for (let element = last?.parentElement; element; element = element.parentElement) {
        ancestors.push(element)
      }
      path = window.location.pathname
      wasDisabled = false
    }

    // After a click the user is where they pointed, also when that is not a control.
    function forget() {
      last = null
    }

    function restore() {
      if (!last) {
        return
      }
      wasDisabled ||= last.matches(':disabled')
      const removed = !last.isConnected
      const active = document.activeElement
      if ((!removed && !wasDisabled) || (active !== document.body && active !== last)) {
        return
      }
      // A disabled control can still be the active element for a moment. It is left until it is removed or enabled.
      const survivor = ancestors.find((element) => element.isConnected)
      const scope = survivor?.closest<HTMLElement>('[data-focus-scope]')
      if (scope && path === window.location.pathname) {
        scope.querySelector<HTMLElement>(controls)?.focus()
      } else if (!removed) {
        if (!last.matches(':disabled')) {
          wasDisabled = false
          last.focus()
        }
      } else {
        const section = path === window.location.pathname ? survivor?.closest('section') : null
        const heading = section?.querySelector('h2') ?? document.querySelector<HTMLElement>('main h1')
        if (heading) {
          heading.tabIndex = -1
          heading.focus()
        }
      }
    }

    const observer = new MutationObserver(restore)
    observer.observe(document.body, { subtree: true, childList: true, attributes: true, attributeFilter: ['disabled'] })
    document.addEventListener('focusin', remember)
    document.addEventListener('pointerdown', forget)
    return () => {
      observer.disconnect()
      document.removeEventListener('focusin', remember)
      document.removeEventListener('pointerdown', forget)
    }
  }, [])
}
