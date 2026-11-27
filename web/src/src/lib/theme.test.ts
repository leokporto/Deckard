import { describe, expect, it } from 'vitest'
import { setSystemDark } from '@/test/matchMedia'
import { getActiveTheme, initTheme, setChoice, subscribe } from './theme'

const root = () => document.documentElement
const isDark = () => root().classList.contains('dark')

describe('Theme without a choice', () => {
  it('starts in Nord when the system is dark', () => {
    setSystemDark(true)
    initTheme()

    expect(isDark()).toBe(true)
    expect(root().style.colorScheme).toBe('dark')
  })

  it('starts in Off-white when the system is light or declares nothing', () => {
    initTheme()

    expect(isDark()).toBe(false)
    expect(root().style.colorScheme).toBe('light')
  })

  it('follows the system live and notifies the subscribers', () => {
    initTheme()
    const seen: string[] = []
    subscribe(() => seen.push(getActiveTheme()))

    setSystemDark(true)
    expect(isDark()).toBe(true)
    setSystemDark(false)
    expect(isDark()).toBe(false)
    expect(seen).toEqual(['dark', 'light'])
  })
})

describe('Theme with a choice', () => {
  it('ignores the system once the user chose', () => {
    initTheme()
    setChoice('light')

    setSystemDark(true)

    expect(isDark()).toBe(false)
    expect(getActiveTheme()).toBe('light')
    expect(root().style.colorScheme).toBe('light')
  })
})
