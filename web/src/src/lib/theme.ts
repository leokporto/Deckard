import { useSyncExternalStore } from 'react'

/**
 * The interface theme (feature 006, research R5). "light" is Off-white, "dark" is Nord.
 *
 * Without a choice the theme follows the system (prefers-color-scheme), live. Once the user chooses,
 * the choice wins. The effective theme is the class "dark" on <html>, read by the CSS tokens.
 * Plain module, no React context: main.tsx applies it before the first render.
 */
export type Theme = 'light' | 'dark'

const darkQuery = '(prefers-color-scheme: dark)'

let choice: Theme | null = null
let applied: Theme | null = null
let systemListener: (() => void) | null = null
const listeners = new Set<() => void>()

function systemTheme(): Theme {
  return typeof window.matchMedia === 'function' && window.matchMedia(darkQuery).matches ? 'dark' : 'light'
}

export function getActiveTheme(): Theme {
  return choice ?? systemTheme()
}

export function getChoice(): Theme | null {
  return choice
}

function apply() {
  const theme = getActiveTheme()
  const root = document.documentElement
  root.classList.toggle('dark', theme === 'dark')
  root.style.colorScheme = theme
  if (theme !== applied) {
    applied = theme
    for (const listener of [...listeners]) listener()
  }
}

/** Applies the current theme and starts following the system while there is no choice. Idempotent. */
export function initTheme() {
  if (!systemListener && typeof window.matchMedia === 'function') {
    systemListener = () => {
      if (choice === null) apply()
    }
    window.matchMedia(darkQuery).addEventListener('change', systemListener)
  }
  apply()
}

/** Sets the user's choice; null means "follow the system". */
export function setChoice(theme: Theme | null) {
  choice = theme
  apply()
}

export function subscribe(listener: () => void): () => void {
  listeners.add(listener)
  return () => listeners.delete(listener)
}

export function useActiveTheme(): Theme {
  return useSyncExternalStore(subscribe, getActiveTheme, getActiveTheme)
}

/** Back to "no choice, nothing applied" between tests. */
export function resetThemeForTests() {
  if (systemListener && typeof window.matchMedia === 'function') {
    window.matchMedia(darkQuery).removeEventListener('change', systemListener)
  }
  systemListener = null
  choice = null
  applied = null
  listeners.clear()
  document.documentElement.classList.remove('dark')
  document.documentElement.style.colorScheme = ''
}
