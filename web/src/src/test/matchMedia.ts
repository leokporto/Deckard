/**
 * A controllable `prefers-color-scheme` for jsdom, which has no matchMedia (feature 006, research R11).
 * Installed by test/setup.ts; tests flip the system theme with {@link setSystemDark}.
 */
type ChangeListener = (event: MediaQueryListEvent) => void

let prefersDark = false
const listeners = new Set<ChangeListener>()

function createMediaQueryList(query: string): MediaQueryList {
  const isDarkQuery = query.includes('prefers-color-scheme: dark')
  return {
    media: query,
    get matches() {
      return isDarkQuery && prefersDark
    },
    onchange: null,
    addEventListener: (_type: string, listener: ChangeListener) => {
      if (isDarkQuery) listeners.add(listener)
    },
    removeEventListener: (_type: string, listener: ChangeListener) => {
      listeners.delete(listener)
    },
    addListener: (listener: ChangeListener) => {
      if (isDarkQuery) listeners.add(listener)
    },
    removeListener: (listener: ChangeListener) => {
      listeners.delete(listener)
    },
    dispatchEvent: () => true,
  } as unknown as MediaQueryList
}

export function installMatchMedia() {
  Object.defineProperty(window, 'matchMedia', { configurable: true, writable: true, value: createMediaQueryList })
}

/** Changes the system theme and notifies the listeners, like the OS switching with the page open. */
export function setSystemDark(dark: boolean) {
  prefersDark = dark
  const event = { matches: dark, media: '(prefers-color-scheme: dark)' } as MediaQueryListEvent
  for (const listener of [...listeners]) listener(event)
}

export function resetMatchMedia() {
  prefersDark = false
  listeners.clear()
}
