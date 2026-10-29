import '@testing-library/jest-dom/vitest'
import { vi } from 'vitest'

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
