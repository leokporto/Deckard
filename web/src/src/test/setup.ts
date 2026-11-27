import '@testing-library/jest-dom/vitest'
import { afterEach, vi } from 'vitest'
import { resetThemeForTests } from '@/lib/theme'
import { installMatchMedia, resetMatchMedia } from './matchMedia'

// jsdom has no matchMedia; the theme follows prefers-color-scheme (feature 006). Light by default,
// and every test starts with no theme choice.
installMatchMedia()
afterEach(() => {
  resetThemeForTests()
  resetMatchMedia()
})

// MSAL needs real tenant settings; tests never call the API through it.
vi.mock('@/app/auth', () => ({
  apiScopes: [],
  msal: {},
  ensureSignedIn: async () => true,
}))

// Radix (tooltip, popover, select) measures elements with ResizeObserver, which jsdom lacks.
class ResizeObserverStub {
  observe() {}
  unobserve() {}
  disconnect() {}
}
globalThis.ResizeObserver ??= ResizeObserverStub
